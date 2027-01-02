// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createProgramEvents } from "./host-program-events.mjs";
import { openHostSession } from "./host-session.mjs";
import { NetWasmExitError, NetWasmHostError } from "./managed-errors.mjs";

// Modules whose initializer, event loop, collectors and `call` are the test's own functions, and whose `trap` traps.
// The second has no collectors.
const compile = base64 => WebAssembly.compile(Buffer.from(base64, "base64"));
const complete = await compile("AGFzbQEAAAABFARgAABgAAF/YAN/f38Bf2ABfwF/AlEGBHRlc3QKaW5pdGlhbGl6ZQAABHRlc3QDcnVuAAEEdGVzdAZyZXN1bWUAAgR0ZXN0BGlkbGUAAQR0ZXN0BXF1aWV0AAEEdGVzdARjYWxsAAMDAgEABQMBAAEHiwEIDWNtMzJwMl9tZW1vcnkCAAR0cmFwAAYRY20zMnAyX2luaXRpYWxpemUAABJuZXR3YXNtLmV2ZW50cy5ydW4AARduZXR3YXNtLmV2ZW50cy5jYWxsYmFjawACEWNvbGxlY3Rfd2hlbl9pZGxlAAMSY29sbGVjdF93aGVuX3F1aWV0AAQEY2FsbAAFCgUBAwAACwA0BG5hbWUBLQYACmluaXRpYWxpemUBA3J1bgIGcmVzdW1lAwRpZGxlBAVxdWlldAUEY2FsbA==");
const withoutCollectors = await compile("AGFzbQEAAAABFARgAABgAAF/YAN/f38Bf2ABfwF/AjgEBHRlc3QKaW5pdGlhbGl6ZQAABHRlc3QDcnVuAAEEdGVzdAZyZXN1bWUAAgR0ZXN0BGNhbGwAAwMCAQAFAwEAAQdiBg1jbTMycDJfbWVtb3J5AgAEdHJhcAAEEWNtMzJwMl9pbml0aWFsaXplAAASbmV0d2FzbS5ldmVudHMucnVuAAEXbmV0d2FzbS5ldmVudHMuY2FsbGJhY2sAAgRjYWxsAAMKBQEDAAALACcEbmFtZQEgBAAKaW5pdGlhbGl6ZQEDcnVuAgZyZXN1bWUDBGNhbGw=");

// The session of a program, and what the program and the session did.
async function open({ module = complete, createEvents = createProgramEvents, functions = {}, createImports = () => ({}), createExports, options = {} } = {}) {
  const seen = { calls: [] };
  const program = {
    createEvents, initializeExport: "cm32p2_initialize", memoryExport: "cm32p2_memory", stringLengthOffset: 4, stringDataOffset: 8,
    createImports(host) {
      seen.host = host;
      const record = (name, result) => (...values) => {
        seen.calls.push(name);
        return functions[name] === undefined ? result : functions[name](host, ...values);
      };
      return {
        test: {
          initialize: record("initialize"), run: record("run", 0), resume: record("resume", 0),
          idle: record("idle", 0), quiet: record("quiet", 0), call: record("call", 0),
        },
        ...createImports(host),
      };
    },
    createWasiImports(host, wasi) {
      seen.wasi = wasi;
      return {};
    },
    createExports: createExports ?? (host => ({ call: value => run(host, "call", value), trap: () => run(host, "trap") })),
  };
  const opening = openHostSession(program, module, {
    modules: {}, observeImport: undefined, wasi: { environment: [] },
    output: { reportImmediate() {}, reportEnriched() {} }, loadArtifacts: async () => null, stackTraceSymbols: [], ...options,
  });
  seen.opening = opening;
  return { seen, session: await opening };
}

// A generated export's line, in short: a crash is the session's failure, and the loop runs after the call.
function run(host, name, ...values) {
  host.assertAvailable();
  try { return host.exports[name](...values); } catch (error) {
    if (error instanceof WebAssembly.RuntimeError) host.fail(error);
    throw error;
  } finally { host.turn(); }
}

const settled = () => new Promise(resolve => setImmediate(resolve));

test("the program is initialized, then its loop runs once, and again after each call", async () => {
  const { seen, session } = await open({ functions: { call: (_, value) => value + 1 } });
  assert.deepEqual(seen.calls, ["initialize", "run"]);
  assert.deepEqual(seen.wasi.environment, []);
  assert.equal(session.exports.call(4), 5);
  assert.deepEqual(seen.calls, ["initialize", "run", "call", "run"]);
  await session.close();
  assert.equal(await session.failure, null);
});

test("a program without an event loop opens, answers calls, gets JavaScript's work and closes", async () => {
  const { seen, session } = await open({ createEvents: null, functions: { call: (_, value) => value + 1 } });
  assert.equal(session.exports.call(4), 5);
  seen.host.deliver(() => seen.calls.push("delivered"));
  assert.deepEqual(seen.calls, ["initialize", "call", "delivered"]);
  await session.close();
  assert.equal(await session.failure, null);
});

test("a program without an event loop still fails its session when it traps", async () => {
  const { session } = await open({ createEvents: null });
  assert.throws(() => session.exports.trap(), WebAssembly.RuntimeError);
  assert.ok((await session.failure).cause instanceof WebAssembly.RuntimeError);
});

test("the loop runs after a call that threw too", async () => {
  const { seen, session } = await open({ functions: { call: () => { throw new Error("app"); } } });
  assert.throws(() => session.exports.call(1), { message: "app" });
  assert.equal(seen.calls.at(-1), "run");
  await session.close();
});

test("work JavaScript finished gives the program a turn, and its failure ends the session", async () => {
  const { seen, session } = await open();
  seen.host.deliver(() => seen.calls.push("delivered"));
  assert.deepEqual(seen.calls.slice(-2), ["delivered", "run"]);
  const cause = new WebAssembly.RuntimeError("unreachable");
  seen.host.deliver(() => { throw cause; });
  const failure = await session.failure;
  assert.ok(failure instanceof NetWasmHostError);
  assert.equal(failure.cause, cause);
});

test("a crash ends the session with its cause, and later calls get that failure", async () => {
  const { seen, session } = await open();
  let trap;
  assert.throws(() => session.exports.trap(), error => { trap = error; return error instanceof WebAssembly.RuntimeError; });
  const failure = await session.failure;
  assert.equal(failure.cause, trap);
  const before = seen.calls.length;
  assert.throws(() => session.exports.trap(), error => error === failure);
  assert.equal(session.collectWhenIdle(), false);
  assert.equal(session.collectWhenQuiet(), 0);
  await settled();
  assert.equal(seen.calls.length, before, "nothing entered the program again");
  await session.close();
});

test("a loop that fails ends the session", async () => {
  const cause = new WebAssembly.RuntimeError("unreachable");
  let runs = 0;
  const { session } = await open({ functions: { run: () => { if (++runs === 2) throw cause; return 0; } } });
  session.exports.call(0);
  assert.equal((await session.failure).cause, cause);
});

test("an exit ends the session with its code", async () => {
  const { seen, session } = await open();
  const exit = new NetWasmExitError(3);
  seen.host.halt(exit);
  assert.equal(await session.failure, exit);
  assert.throws(() => seen.host.assertAvailable(), error => error === exit);
  // Only its first end is the session's.
  seen.host.halt(new NetWasmExitError(4));
  assert.equal(await session.failure, exit);
});

test("an exit or a trap while the program initializes fails the opening", async () => {
  const exit = new NetWasmExitError(4);
  const trap = new WebAssembly.RuntimeError("unreachable");
  const starting = initialize => open({ functions: { initialize } });
  await assert.rejects(starting(host => { host.halt(exit); throw exit; }), error => error === exit);
  // A JavaScript frame of the program may have caught the exit's error.
  await assert.rejects(starting(host => host.halt(exit)), error => error === exit);
  await assert.rejects(starting(() => { throw trap; }), error => error === trap);
});

test("a call before the program is ready is refused", async () => {
  let refused;
  await open({ functions: { initialize: host => { try { host.assertAvailable(); } catch (error) { refused = error; } } } });
  assert.match(refused.message, /not ready/);
});

test("a closed session refuses calls, delivers nothing and closes once", async () => {
  const { seen, session } = await open();
  const closing = session.close();
  assert.equal(session.close(), closing);
  assert.throws(() => session.exports.trap(), /session is closed/);
  await closing;
  seen.host.deliver(() => seen.calls.push("late"));
  assert.equal(seen.calls.includes("late"), false);
  assert.equal(session.collectWhenIdle(), false);
  assert.equal(await session.failure, null);
});

test("the collectors' answers are read, and a failure of theirs ends the session", async () => {
  const cause = new WebAssembly.RuntimeError("unreachable");
  let idle = 2;
  let quiet = () => 200;
  const { session } = await open({ functions: { idle: () => idle, quiet: () => quiet() } });
  assert.equal(session.collectWhenQuiet(), 200);
  quiet = () => { throw cause; };
  assert.equal(session.collectWhenIdle(), true);
  idle = 0;
  assert.equal(session.collectWhenIdle(), false);
  assert.equal(session.collectWhenQuiet(), 0);
  assert.equal((await session.failure).cause, cause);
});

test("a runtime without collectors has none to call", async () => {
  const { session } = await open({ module: withoutCollectors });
  assert.equal(session.collectWhenIdle, null);
  assert.equal(session.collectWhenQuiet, null);
  await session.close();
});

test("what cannot be released is reported by close, and is the failure of a session without one", async () => {
  const { seen, session } = await open();
  const cause = new Error("abort failed");
  seen.host.pendingExports.add(() => { throw cause; });
  await assert.rejects(session.close(), AggregateError);
  assert.ok(await session.failure instanceof AggregateError);
});

test("a crash stays the session's failure when its clean-up fails too", async () => {
  const { seen, session } = await open();
  seen.host.pendingExports.add(() => { throw new Error("abort failed"); });
  assert.throws(() => session.exports.trap(), WebAssembly.RuntimeError);
  // An unhandled rejection of the close the session started itself would fail this test.
  await settled();
  assert.ok((await session.failure).cause instanceof WebAssembly.RuntimeError);
  await assert.rejects(session.close(), AggregateError);
});

test("a missing import fails the opening, and a failed clean-up is reported with it", async () => {
  await assert.rejects(open({ createImports: () => ({ test: {} }) }), WebAssembly.LinkError);
  await assert.rejects(open({
    createImports(host) {
      host.pendingExports.add(() => { throw new Error("abort failed"); });
      return { test: {} };
    },
  }), error => error instanceof AggregateError && error.errors[0] instanceof WebAssembly.LinkError && error.errors.length === 2);
});
