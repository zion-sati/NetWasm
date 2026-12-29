// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { runHostCommand } from "./host-command-session.mjs";
import { collectingErrors, commandModules, createTestCommand } from "./host-command.test-support.mjs";
import { exitWithCode } from "./host-wasi-exit.mjs";
import { createWaits } from "./host-waits.mjs";

const compiled = Object.fromEntries(await Promise.all(Object.entries(commandModules)
  .map(async ([name, bytes]) => [name, await WebAssembly.compile(bytes)])));
const trap = () => { throw new WebAssembly.RuntimeError("unreachable"); };

async function run(module, functions, { changeProgram = program => program, ...options } = {}) {
  const seen = { reports: [] };
  const program = changeProgram(createTestCommand({ functions, seen }));
  const { result, errors } = await collectingErrors(() => runHostCommand(program, compiled[module], {
    instantiate: WebAssembly.instantiate, modules: {}, wasi: {}, stackTraceSymbols: [], loadArtifacts: async () => ({}),
    output: { reportImmediate: event => seen.reports.push(event.typeId), reportEnriched() {} }, ...options,
  }));
  return { errors, result, seen };
}

test("the exit code is what Main returns, and 0 when it returns nothing", async () => {
  const given = [];
  const { result } = await run("code", { run: (_, argument) => { given.push(argument); return 7; } });
  assert.equal(result.completionKind, "normal");
  assert.equal(result.exitCode, 7);
  assert.deepEqual(given, [0]);
  assert.equal((await run("nothing", { run() {} })).result.exitCode, 0);
});

test("an asynchronous Main runs until its loop ends", async () => {
  const calls = [];
  const { result, seen } = await run("asynchronous", {
    run(host) {
      calls.push("run");
      queueMicrotask(() => queueMicrotask(() => host.deliver(() => calls.push("delivered"))));
      return 2 | 1 << 4;
    },
    resume: (_, ...event) => { calls.push(event); return calls.length < 4 ? 1 : 0; },
    code: () => { calls.push("code"); return 3; },
  }, {
    changeProgram: program => ({
      ...program,
      createWasiImports(host) {
        createWaits(host, null).waitables.createSet();
        return {};
      },
    }),
  });
  assert.deepEqual(calls, ["run", "delivered", [0, 0, 0], [0, 0, 0], "code"]);
  assert.equal(result.exitCode, 3);
  assert.throws(() => seen.host.assertAvailable(), /The program has ended/);
});

test("work that JavaScript queues while Main waits gets a turn", async () => {
  const { result } = await run("asynchronous", {
    run(host) { queueMicrotask(() => host.turn()); return 2; }, resume: () => 0, code: () => 4,
  }, { changeProgram: program => ({ ...program, createWasiImports(host) { createWaits(host, null); return {}; } }) });
  assert.equal(result.exitCode, 4);
});

test("the program's own exit is a normal end, also when JavaScript catches it", async () => {
  const exit = host => exitWithCode(host.halt)(5);
  assert.equal((await run("code", { run: exit })).result.exitCode, 5);
  assert.equal((await run("asynchronous", { run: exit })).result.exitCode, 5);
  const caught = await run("code", { run(host) { try { exit(host); } catch {} return 1; } });
  assert.equal(caught.result.exitCode, 5);
});

test("an unhandled exception is a managed failure with one report", async () => {
  const fail = host => {
    host.reporter.reportTerminalEvent(9, "broken");
    trap();
  };
  for (const { result, seen, errors } of [
    await run("code", { run: fail }),
    await run("asynchronous", { run: () => 1, resume: fail }),
    await run("asynchronous", { run: () => 0, code: fail }),
  ]) {
    assert.equal(result.primaryFailure.code, "managed.failure");
    assert.deepEqual(seen.reports, [9]);
    assert.deepEqual(errors, []);
  }
});

test("a failure of the host's work for the program ends the run", async () => {
  const cause = new Error("broken delivery");
  const { result, errors } = await run("asynchronous", {
    run(host) {
      queueMicrotask(() => {
        host.deliver(() => { throw cause; });
        // Only the first failure counts.
        host.fail(new Error("later"));
      });
      return 1;
    },
  });
  assert.equal(result.primaryFailure.code, "host.command-invoke");
  assert.deepEqual(errors, [["NetWasm host.command-invoke:", cause]]);
});

test("work done after a synchronous Main has nothing to run", async () => {
  const { result, seen } = await run("code", { run(host) { host.turn(); host.deliver(() => {}); return 0; } });
  assert.equal(result.exitCode, 0);
  seen.host.deliver(() => assert.fail("the program has ended"));
});

test("a program that cannot be instantiated is a host failure", async () => {
  const { result, errors, seen } = await run("code", {}, { changeProgram: program => ({ ...program, createImports: () => ({}) }) });
  assert.equal(result.primaryFailure.code, "host.raw-instantiate");
  assert.match(result.primaryFailure.detail, /TypeError/);
  assert.equal(errors.length, 1);
  assert.deepEqual(seen.reports, []);
  const missing = new Error("missing host module app");
  const absent = await run("code", {}, { changeProgram: program => ({ ...program, createImports() { throw missing; } }) });
  assert.equal(absent.result.primaryFailure.detail, "Error: missing host module app");
});

test("a signal that is aborted before Main keeps it from running", async () => {
  const { result } = await run("code", { run: () => assert.fail("Main ran") }, { signal: AbortSignal.abort() });
  assert.equal(result.completionKind, "callerCancellation");
});

test("what cannot be released is a cleanup failure", async () => {
  const { result } = await run("code", { run(host) { host.closing.push(() => { throw new Error("stuck"); }); return 0; } });
  assert.equal(result.completionKind, "hostFailure");
  assert.equal(result.primaryFailure.code, "host.interop-close");
  assert.equal(result.primaryFailure.phase, "cleanup");
  assert.equal(result.primaryFailure.detail, "AggregateError: NetWasm interop cleanup failed");
});

test("what cannot be released after a failed run follows the run's own failure", async () => {
  const cause = new Error("broken Main");
  const { result, errors } = await run("code", {
    run(host) {
      host.closing.push(() => { throw new Error("stuck"); });
      throw cause;
    },
  });
  assert.equal(result.primaryFailure.code, "host.command-invoke");
  assert.deepEqual(result.cleanupFailures.map(failure => failure.code), ["host.interop-close"]);
  assert.deepEqual(errors.map(([label]) => label), ["NetWasm host.command-invoke:", "NetWasm host.interop-close:"]);
});
