// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createHostInstance } from "./host-instance.mjs";
import { NetWasmExitError } from "./managed-errors.mjs";

const crash = () => new WebAssembly.RuntimeError("unreachable");

// Opens an instance of a program whose lines give the test the host and the services.
function open({ exports = {}, available = () => {}, deliverable = () => {}, waits } = {}) {
  const seen = { failures: [], completions: [], turns: 0, reports: [], enriched: [] };
  const memory = new WebAssembly.Memory({ initial: 1 });
  const program = {
    memoryExport: "memory", stringLengthOffset: 4, stringDataOffset: 8,
    createImports(host, context) { Object.assign(seen, { host }, context); return { app: {} }; },
    createWasiImports(host, wasi) { host.waits = waits; return { wasi: { host, ...wasi } }; },
    createExports: host => ({ run: () => host.exports.run() }),
  };
  const instance = createHostInstance(program, {
    modules: { app: {} },
    wasi: { environment: [] },
    observeImport: undefined,
    lifetime: {
      assertAvailable: available,
      assertAsyncDeliveryAvailable: deliverable,
      observeAsyncCompletion: error => seen.completions.push(error),
      observeAsyncFailure: cause => seen.failures.push(cause),
      turn: () => { seen.turns++; },
    },
    output: { reportImmediate: event => seen.reports.push(event), reportEnriched: event => seen.enriched.push(event) },
    loadArtifacts: async () => null,
    stackTraceSymbols: [],
  });
  const boundary = instance.bindInstance({ exports: { memory, run: () => 7, ...exports } });
  return { instance, boundary, seen, host: seen.host, memory };
}

test("the lines get the instance's exports and memory once it exists", () => {
  const { instance, boundary, seen, host, memory } = open();
  assert.deepEqual(instance.imports, { app: {}, wasi: { host, environment: [] } });
  assert.equal(boundary.exports.run(), 7);
  assert.equal(host.memory, memory);
  assert.equal(typeof seen.services.interop_string_length, "function");
  assert.equal(typeof seen.services.error_take, "function");
  assert.equal(typeof seen.services.capture_managed_exception_v1, "function");
  assert.equal(typeof seen.services.report_terminal_exception_v2, "function");
  host.turn();
  assert.equal(seen.turns, 1);
});

test("an action from outside a call enters the module, and its failure is the session's", () => {
  const { host, seen } = open();
  let ran = 0;
  host.deliver(() => { ran++; });
  assert.deepEqual([ran, seen.completions, seen.failures], [1, [undefined], []]);
  const cause = crash();
  host.deliver(() => { throw cause; });
  assert.deepEqual([seen.completions, seen.failures, host.crashed], [[undefined, cause], [cause], true]);
});

test("an action that throws undefined still fails the session, and one of the program's own does not stop it", () => {
  const { host, seen } = open();
  host.deliver(() => { throw undefined; });
  assert.ok(seen.failures[0] instanceof Error);
  assert.equal(host.crashed, false);
});

test("a session that refuses deliveries never runs the action", () => {
  const refused = new Error("closed");
  const { host, seen } = open({ deliverable() { throw refused; } });
  host.deliver(() => assert.fail("ran"));
  assert.deepEqual(seen.failures, [refused]);
});

test("the session's answer comes before the instance's own", () => {
  const ended = new Error("ended");
  let failure = null;
  const { host, instance } = open({ available() { if (failure !== null) throw failure; } });
  host.assertAvailable();
  instance.close();
  assert.throws(() => host.assertAvailable(), { name: "NetWasmHostError", message: "NetWasm export session is closed" });
  failure = ended;
  assert.throws(() => host.assertAvailable(), error => error === ended);
});

test("what enters by itself may do so while the program starts, but not once it closed", () => {
  const starting = new Error("starting");
  const { host, instance } = open({ available() { throw starting; } });
  host.assertDeliverable();
  host.serving = "wasi:random/random get-random-u64";
  assert.throws(() => host.assertDeliverable(), /cannot be called while it waits for/);
  host.serving = undefined;
  instance.close();
  assert.throws(() => host.assertDeliverable(), { name: "NetWasmHostError", message: "NetWasm export session is closed" });
  const refused = new Error("refused");
  assert.throws(() => open({ deliverable() { throw refused; } }).host.assertDeliverable(), error => error === refused);
});

test("what delegates queued runs once, after the code that called them returned", async () => {
  const { host, seen } = open();
  host.turnLater();
  host.turnLater();
  assert.equal(seen.turns, 0);
  await Promise.resolve();
  assert.equal(seen.turns, 1);
  host.turnLater();
  await Promise.resolve();
  assert.equal(seen.turns, 2);
});

test("a managed handle is released only while the program runs", () => {
  const released = [];
  const exports = { handle_release: handle => released.push(handle) };
  const { host, instance } = open({ exports });
  host.releaseManaged(4);
  instance.close();
  host.releaseManaged(5);
  const { host: crashed } = open({ exports });
  crashed.fail(crash());
  crashed.releaseManaged(6);
  assert.deepEqual(released, [4]);
});

test("closing cancels waiting imports, ends waiting exports and releases the handles", () => {
  const { host, instance, seen } = open();
  const calls = [];
  host.pendingImports.set(1, () => calls.push("cancel"));
  host.pendingExports.add(error => calls.push(error));
  const handle = host.handles.acquire({});
  const reason = new Error("why");
  instance.close(reason);
  assert.equal(calls[0], "cancel");
  assert.equal(calls[1].message, "NetWasm export session is closed");
  assert.equal(calls[1].cause, reason);
  assert.deepEqual([host.pendingImports.size, host.pendingExports.size], [0, 0]);
  assert.throws(() => host.handles.get(handle));
  // A delivery after the close reports no completion: there is no event loop left to run.
  host.deliver(() => {});
  assert.deepEqual(seen.completions, []);
});

test("closing ends what the program's parts of the host added", () => {
  const waits = {};
  const { host, instance } = open({ waits });
  assert.equal(instance.waits, waits);
  const ended = [];
  host.closing.push(() => ended.push("waits"), () => ended.push("files"));
  instance.close();
  assert.deepEqual(ended, ["waits", "files"]);
});

test("a module that crashed or halted is not entered to cancel its imports", () => {
  for (const reason of [crash(), new NetWasmExitError(3)]) {
    const { host, instance, seen } = open();
    if (reason instanceof NetWasmExitError) {
      host.halt(reason);
      assert.deepEqual(seen.failures, [reason]);
    }
    let ending;
    host.pendingImports.set(1, () => assert.fail("entered"));
    host.pendingExports.add(error => { ending = error; });
    instance.close(reason);
    assert.equal(ending.cause, reason);
    assert.equal(host.crashed, true);
  }
});

test("the program is not called while it waits for the app's own function", () => {
  const { host } = open();
  host.serving = "wasi:clocks/system-clock now";
  assert.throws(() => host.assertAvailable(), { name: "NetWasmHostError", message: /while it waits for wasi:clocks\/system-clock now$/ });
  host.serving = undefined;
  host.assertAvailable();
});

test("the first crash stays the cause", () => {
  const { host, instance } = open();
  const first = crash();
  let ending;
  host.pendingExports.add(error => { ending = error; });
  host.fail(first);
  host.fail(crash());
  instance.close(new Error("later"));
  assert.equal(ending.cause, first);
});

test("closing does everything before it reports what failed", () => {
  const { host, instance } = open();
  const failure = new Error("cancel");
  let ended = false;
  host.pendingImports.set(1, () => { throw failure; });
  host.pendingExports.add(() => { ended = true; });
  assert.throws(() => instance.close(), error => error instanceof AggregateError && error.errors[0] === failure);
  assert.equal(ended, true);
});

test("an unhandled exception is reported, and one offered back to JavaScript is not", async () => {
  const { host, instance, seen } = open();
  seen.services.report_terminal_exception_v2(5, 0, 0, 0, 0);
  seen.services.error_offer_export(host.handles.acquire(new Error("offered")));
  seen.services.report_terminal_exception_v2(6, 0, 0, 0, 0);
  await instance.drainTerminalReports();
  assert.deepEqual(seen.reports.map(event => event.typeId), [5]);
  assert.deepEqual(seen.enriched.map(event => event.typeId), [5]);
  assert.equal(instance.consumeTerminalEvent().typeId, 6);
});

test("a captured exception is stored by handle and read once", async () => {
  const { host, seen } = open();
  const handle = seen.services.capture_managed_exception_v1(9, 0, 0, 0, 0);
  const payload = await host.readException(handle);
  assert.equal(payload.typeId, 9);
  assert.throws(() => host.handles.get(handle));
});
