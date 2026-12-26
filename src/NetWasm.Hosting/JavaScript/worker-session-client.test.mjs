// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import {
  createWorkerSessionClient,
  NetWasmWorkerError,
} from "./worker-session-client.mjs";

const digest = "1".repeat(64);
const startup = Object.freeze({ buildFingerprint: digest, manifestSha256: digest });

class FakeWorker {
  listeners = new Map();
  sent = [];
  terminations = 0;
  postFailure = null;
  terminateFailure = null;

  addEventListener(kind, listener) {
    const values = this.listeners.get(kind) ?? [];
    values.push(listener);
    this.listeners.set(kind, values);
  }
  removeEventListener(kind, listener) {
    this.listeners.set(kind, (this.listeners.get(kind) ?? []).filter(value => value !== listener));
  }
  postMessage(message) {
    if (this.postFailure !== null) throw this.postFailure;
    this.sent.push(message);
  }
  terminate() {
    this.terminations++;
    if (this.terminateFailure !== null) throw this.terminateFailure;
  }
  emit(kind, value = {}) {
    for (const listener of [...(this.listeners.get(kind) ?? [])]) listener(value);
  }
}

function fixture(overrides = {}) {
  const worker = overrides.worker ?? new FakeWorker();
  const client = createWorkerSessionClient({
    generation: "generation-1",
    operations: ["add", "fail"],
    startup,
    worker,
    ...overrides,
  });
  return { client, worker };
}

const ready = (overrides = {}) => ({ data: {
  protocolVersion: 2,
  generation: "generation-1",
  kind: "ready",
  operations: ["add", "fail"],
  ...overrides,
} });
const result = (requestId, value, overrides = {}) => ({ data: {
  protocolVersion: 2, generation: "generation-1", kind: "result", requestId, value,
  ...overrides,
} });
const failure = (requestId, overrides = {}) => ({ data: {
  protocolVersion: 2, generation: "generation-1", kind: "failure", requestId,
  error: {
    category: "guestFailure",
    detail: "NetWasmManagedError: managed failure",
    message: "managed failure",
    operation: "fail",
    stack: "remote",
  },
  ...overrides,
} });
const closed = (overrides = {}) => ({ data: {
  protocolVersion: 2, generation: "generation-1", kind: "closed", ...overrides,
} });

// Issue #139: a client the page creates without a generation makes its own
// with crypto.getRandomValues, which works outside a secure context, where
// crypto.randomUUID does not exist.
test("creates a random generation when the page gives none", async () => {
  const randomUUID = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(crypto), "randomUUID");
  Object.defineProperty(Object.getPrototypeOf(crypto), "randomUUID", { configurable: true, value: undefined });
  try {
    const generations = [];
    for (let index = 0; index < 2; index++) {
      const worker = new FakeWorker();
      // As for the other optional options, null is the same as none.
      const client = createWorkerSessionClient(
        index === 0 ? { operations: ["add"], startup, worker } : { generation: null, operations: ["add"], startup, worker });
      assert.match(client.generation, /^[0-9a-f]{32}$/u);
      assert.equal(worker.sent[0].generation, client.generation);
      worker.emit("message", ready({ generation: client.generation, operations: ["add"] }));
      await client.ready;
      generations.push(client.generation);
    }
    assert.notEqual(generations[0], generations[1]);
  } finally {
    Object.defineProperty(Object.getPrototypeOf(crypto), "randomUUID", randomUUID);
  }
});

// Issue #126: calls run concurrently in the worker, as page calls do.
test("starts one generation and dispatches every accepted call without waiting for earlier ones", async () => {
  const { client, worker } = fixture();
  assert.equal(client.generation, "generation-1");
  assert.deepEqual(worker.sent, [{
    protocolVersion: 2, generation: "generation-1", kind: "initialize", environment: {}, startup,
  }]);
  const first = client.invoke("add", [20, 22]);
  const second = client.invoke("add", [1, 2]);
  assert.equal(worker.sent.length, 1);
  worker.emit("message", ready());
  await client.ready;
  assert.deepEqual(worker.sent.slice(1).map(message => message.requestId), [1, 2]);
  worker.emit("message", result(2, 3));
  assert.equal(await second, 3);
  worker.emit("message", result(1, 42));
  assert.equal(await first, 42);
  const third = client.invoke("add", [0, 7]);
  assert.equal(worker.sent.at(-1).requestId, 3);
  worker.emit("message", result(3, 7));
  assert.equal(await third, 7);
});

// Calls made while the worker starts wait in a queue, which is sent in order once it is
// ready; shifting it made each call cost time in proportion to those behind it.
test("sending calls queued during startup costs the same per call however many wait", async () => {
  const { client, worker } = fixture();
  const count = 200_000;
  const calls = [];
  for (let index = 0; index < count; index++) calls.push(client.invoke("add", [index, 0]));
  const start = performance.now();
  worker.emit("message", ready());
  assert.ok(performance.now() - start < 2000, `took ${performance.now() - start} ms`);
  await client.ready;
  assert.equal(worker.sent.length, count + 1);
  assert.deepEqual([worker.sent[1].requestId, worker.sent.at(-1).requestId], [1, count]);
  for (let requestId = 1; requestId <= count; requestId++) worker.emit("message", result(requestId, requestId));
  assert.equal((await Promise.all(calls)).length, count);
});

test("snapshots byte views when calls are accepted", async () => {
  const { client, worker } = fixture();
  const backing = new Uint8Array(8);
  const input = backing.subarray(2, 5);
  input.set([1, 2, 3]);
  const pending = client.invoke("add", [input]);
  backing.fill(9);
  structuredClone(backing.buffer, { transfer: [backing.buffer] });
  worker.emit("message", ready());
  await client.ready;
  assert.deepEqual(worker.sent.at(-1).arguments[0], Uint8Array.of(1, 2, 3));
  assert.equal(worker.sent.at(-1).arguments[0].buffer.byteLength, 3);
  assert.notEqual(worker.sent.at(-1).arguments[0], input);
  worker.emit("message", result(1, 6));
  assert.equal(await pending, 6);

  if (typeof SharedArrayBuffer === "function") {
    const shared = new Uint8Array(new SharedArrayBuffer(3));
    shared.set([4, 5, 6]);
    const sharedPending = client.invoke("add", [shared]);
    shared.fill(8);
    assert.deepEqual(worker.sent.at(-1).arguments[0], Uint8Array.of(4, 5, 6));
    assert.equal(worker.sent.at(-1).arguments[0].buffer instanceof SharedArrayBuffer, false);
    worker.emit("message", result(2, 15));
    assert.equal(await sharedPending, 15);
  }

  const memory = new WebAssembly.Memory({ initial: 1 });
  const wasmView = new Uint8Array(memory.buffer, 10, 3);
  wasmView.set([7, 8, 9]);
  const wasmPending = client.invoke("add", [wasmView]);
  memory.grow(1);
  assert.deepEqual(worker.sent.at(-1).arguments[0], Uint8Array.of(7, 8, 9));
  worker.emit("message", result(3, 24));
  assert.equal(await wasmPending, 24);
});

test("projects remote failures with a readable stable envelope", async () => {
  const { client, worker } = fixture();
  worker.emit("message", ready());
  await client.ready;
  const pending = client.invoke("fail");
  worker.emit("message", failure(1));
  await assert.rejects(pending, error => error instanceof NetWasmWorkerError
    && error.message === "managed failure" && error.category === "guestFailure"
    && error.detail === "NetWasmManagedError: managed failure"
    && error.operation === "fail" && error.remoteStack === "remote");
});

test("preserves managed worker details separately from the remote JavaScript stack", async () => {
  for (const message of ["original 🌏", ""]) {
    const { client, worker } = fixture();
    worker.emit("message", ready());
    await client.ready;
    const managed = { typeId: 7, typeName: "System.FormatException", message, stackTrace: "managed trace" };
    const pending = client.invoke("fail");
    worker.emit("message", failure(1, { error: {
      category: "guestFailure", detail: null, message, operation: "fail", stack: "JavaScript stack", managed,
    } }));
    await assert.rejects(pending, error => error instanceof NetWasmWorkerError
      && error.message === message && error.detail === null && error.remoteStack === "JavaScript stack"
      && error.managed.message === message && error.managed.stackTrace === "managed trace"
      && error.managed.typeId === 7 && Object.isFrozen(error.managed));
    const subsequent = client.invoke("add", [20, 22]);
    worker.emit("message", result(2, 42));
    assert.equal(await subsequent, 42);
    client.terminate();
  }
});

test("the program's exit ends the client with its code", async () => {
  const envelope = {
    category: "hostFailure", detail: null, message: "The program ended", operation: "session", stack: null,
  };
  for (const exitCode of [0, 3]) {
    const { client, worker } = fixture();
    worker.emit("message", ready());
    await client.ready;
    const waiting = client.invoke("add", [1, 2]);
    worker.emit("message", failure(null, { error: { ...envelope, exitCode } }));
    const ended = error => error instanceof NetWasmWorkerError && error.exitCode === exitCode;
    await assert.rejects(waiting, ended);
    // A call made later learns it too: nothing may have waited when the program ended.
    await assert.rejects(client.invoke("add", [1, 2]), error => ended(error) && error.message === "worker session is closed");
    assert.equal(worker.terminations, 1);
  }
  assert.equal(new NetWasmWorkerError("other").exitCode, null);
  for (const exitCode of [null, "3", 1.5, undefined]) {
    const { client, worker } = fixture();
    worker.emit("message", ready());
    await client.ready;
    const pending = client.invoke("fail");
    worker.emit("message", failure(1, { error: { ...envelope, exitCode } }));
    await assert.rejects(pending, TypeError);
  }
});

test("rejects malformed managed failure envelopes before exposing them to the page", async () => {
  const managed = { typeId: 7, typeName: null, message: "original", stackTrace: null };
  const envelope = {
    category: "guestFailure", detail: null, message: "original", operation: "fail", stack: null, managed,
  };
  for (const error of [
    { ...envelope, managed: {} }, { ...envelope, managed: null },
    { ...envelope, category: "hostFailure" }, { ...envelope, message: "" },
    { ...envelope, [Symbol()]: true },
    { ...envelope, detail: "" }, { ...envelope, detail: " padded" }, { ...envelope, detail: 7 },
    (({ detail, ...rest }) => rest)(envelope),
    Object.defineProperty({ ...envelope }, "managed", { enumerable: true, get() { assert.fail("getter"); } }),
    Object.defineProperty({ ...envelope }, "managed", { enumerable: false, value: managed }),
  ]) {
    const { client, worker } = fixture();
    worker.emit("message", ready());
    await client.ready;
    const pending = client.invoke("fail");
    worker.emit("message", failure(1, { error }));
    await assert.rejects(pending, TypeError);
    assert.equal(worker.terminations, 1);
  }
});

test("aborting a call the worker cannot observe rejects with the signal's reason", async () => {
  const { client, worker } = fixture();
  // Accepted before readiness: aborting it means it is never sent.
  const early = new AbortController();
  const waiting = client.invoke("add", [1], { signal: early.signal });
  early.abort(new Error("early reason"));
  await assert.rejects(waiting, /early reason/);
  worker.emit("message", ready());
  await client.ready;
  assert.equal(worker.sent.filter(message => message.kind === "invoke").length, 0);

  // In flight without a token: abandoned at once; its late reply is dropped.
  const abandoned = new AbortController();
  const running = client.invoke("add", [2], { signal: abandoned.signal });
  const other = client.invoke("add", [3]);
  abandoned.abort();
  await assert.rejects(running, error => error instanceof DOMException && error.name === "AbortError");
  assert.equal(worker.sent.some(message => message.kind === "cancel"), false);
  worker.emit("message", result(2, 2));
  worker.emit("message", result(3, 3));
  assert.equal(await other, 3);

  const aborted = AbortSignal.abort(new Error("already aborted"));
  const sent = worker.sent.length;
  await assert.rejects(client.invoke("add", [4], { signal: aborted }), /already aborted/);
  assert.equal(worker.sent.length, sent);

  // Options without a signal are no signal; a failure leaves an abandoned call's rejection as it was.
  const plain = client.invoke("add", [5], {});
  const gone = new AbortController();
  const dropped = client.invoke("add", [6], { signal: gone.signal });
  gone.abort(new Error("gone"));
  await assert.rejects(dropped, /gone/);
  worker.emit("error", { message: "worker crashed" });
  await assert.rejects(plain, /worker crashed/);
});

test("a task the worker's export canceled rejects with an AbortError, as on the page", async () => {
  const { client, worker } = fixture();
  worker.emit("message", ready());
  await client.ready;
  const canceled = client.invoke("add", [3]);
  assert.equal(Object.hasOwn(worker.sent.at(-1), "cancellable"), false);
  worker.emit("message", failure(1, { error: { ...failure(1).data.error, category: "cancelled" } }));
  await assert.rejects(canceled, error => error instanceof DOMException && error.name === "AbortError"
    && error.message === "managed failure");
  assert.throws(() => fixture({ cancellableOperations: ["add"] }), /options shape/);
});

test("graceful disposal drains accepted work then closes and terminates", async () => {
  const { client, worker } = fixture();
  worker.emit("message", ready());
  await client.ready;
  const first = client.invoke("add", [1, 1]);
  const second = client.invoke("add", [2, 2]);
  const disposal = client.dispose();
  assert.equal(client.dispose(), disposal);
  await assert.rejects(() => client.invoke("add"), /closed/);
  worker.emit("message", result(1, 2));
  assert.equal(await first, 2);
  assert.equal(worker.sent.at(-1).requestId, 2);
  worker.emit("message", result(2, 4));
  assert.equal(await second, 4);
  assert.equal(worker.sent.at(-1).kind, "close");
  worker.emit("message", closed());
  await disposal;
  assert.equal(worker.terminations, 1);
  assert.equal(await client.dispose(), undefined);
  client.terminate();
  assert.equal(worker.terminations, 1);
});

test("disposal requested during startup waits for readiness then closes", async () => {
  const { client, worker } = fixture();
  const disposal = client.dispose();
  assert.equal(worker.sent.length, 1);
  worker.emit("message", ready());
  await client.ready;
  assert.equal(worker.sent.at(-1).kind, "close");
  worker.emit("message", closed());
  await disposal;
});

test("hard termination invalidates startup and every accepted request", async () => {
  const { client, worker } = fixture();
  const retainedMessageListener = worker.listeners.get("message")[0];
  const pending = client.invoke("add");
  client.terminate();
  client.terminate();
  await assert.rejects(client.ready, /terminated/);
  await assert.rejects(pending, /terminated/);
  await assert.rejects(() => client.invoke("add"), /closed/);
  assert.equal(await client.dispose(), undefined);
  retainedMessageListener(ready());
  assert.equal(worker.terminations, 1);

  const readyState = fixture();
  readyState.worker.emit("message", ready());
  await readyState.client.ready;
  const active = readyState.client.invoke("add");
  const queued = readyState.client.invoke("add");
  const disposal = readyState.client.dispose();
  readyState.client.terminate();
  await assert.rejects(active, /terminated/);
  await assert.rejects(queued, /terminated/);
  await assert.rejects(disposal, /terminated/);
});

test("worker failures reject startup, active, queued and disposal state", async () => {
  for (const [kind, event, pattern] of [
    ["error", { message: "browser worker failed" }, /browser worker failed/],
    ["error", {}, /worker execution failed/],
    ["messageerror", {}, /message delivery failed/],
  ]) {
    const starting = fixture();
    const retainedFailureListener = starting.worker.listeners.get(kind)[0];
    starting.worker.emit(kind, event);
    await assert.rejects(starting.client.ready, pattern);
    const disposal = starting.client.dispose();
    assert.equal(starting.client.dispose(), disposal);
    await assert.rejects(disposal, pattern);
    assert.equal(starting.worker.terminations, 1);
    retainedFailureListener(event);
  }

  const running = fixture();
  running.worker.emit("message", ready());
  await running.client.ready;
  const active = running.client.invoke("add");
  const queued = running.client.invoke("add");
  const disposal = running.client.dispose();
  running.worker.emit("error", { message: "failed" });
  await assert.rejects(active, /failed/);
  await assert.rejects(queued, /failed/);
  await assert.rejects(disposal, /failed/);
  running.worker.emit("error", { message: "later" });

  const terminal = fixture();
  terminal.worker.emit("message", ready());
  await terminal.client.ready;
  terminal.worker.emit("message", failure(null));
  assert.equal(terminal.worker.terminations, 1);
});

test("ignores stale generations and faults malformed or unexpected responses", async () => {
  const stale = fixture();
  stale.worker.emit("message", ready({ generation: "old" }));
  let settled = false;
  stale.client.ready.finally(() => { settled = true; });
  await Promise.resolve();
  assert.equal(settled, false);
  stale.worker.emit("message", ready());
  await stale.client.ready;

  const cases = [
    { data: null }, { data: [] }, { data: {} }, ready({ protocolVersion: 1 }),
    ready({ operations: ["add"] }), ready({ operations: null }), ready({ extra: true }),
    ready({ operations: ["add", "add"] }),
    { data: { protocolVersion: 2, generation: "generation-1", kind: "other" } },
    result(7, 1), result(0, 1), result(1, 1, { requestId: null }), closed(),
    failure(null, { error: null }),
    failure(null, { error: { category: "", message: "", operation: 1, stack: 1 } }),
    { data: Object.defineProperty(result(1, 1).data, "value", {
      enumerable: true, get: () => 1,
    }) },
  ];
  for (const event of cases) {
    const state = fixture();
    if (event !== cases[0] && event.data?.kind !== "ready") {
      state.worker.emit("message", ready());
      await state.client.ready;
    }
    state.worker.emit("message", event);
    if (state.client.ready) await assert.rejects(state.client.ready, TypeError).catch(() => {});
    assert.equal(state.worker.terminations, 1);
  }
});

test("contains post and terminate failures and validates composition", async () => {
  const postWorker = new FakeWorker();
  postWorker.postFailure = new Error("post failed");
  const postClient = createWorkerSessionClient({
    generation: "generation-1", operations: [], startup, worker: postWorker,
  });
  await assert.rejects(postClient.ready, /post failed/);

  const nonErrorWorker = new FakeWorker();
  nonErrorWorker.postFailure = "private";
  const nonErrorClient = createWorkerSessionClient({
    generation: "generation-1", operations: [], startup, worker: nonErrorWorker,
  });
  await assert.rejects(nonErrorClient.ready, /worker session failed/);

  const invokePost = fixture();
  invokePost.worker.emit("message", ready());
  await invokePost.client.ready;
  invokePost.worker.postFailure = new Error("invoke post failed");
  await assert.rejects(invokePost.client.invoke("add"), /invoke post failed/);
  assert.equal(invokePost.worker.terminations, 1);

  const closePost = fixture();
  closePost.worker.emit("message", ready());
  await closePost.client.ready;
  closePost.worker.postFailure = new Error("close post failed");
  await assert.rejects(closePost.client.dispose(), /close post failed/);

  const failedTerminate = fixture();
  failedTerminate.worker.emit("message", ready());
  await failedTerminate.client.ready;
  failedTerminate.worker.terminateFailure = new Error("private failure");
  failedTerminate.worker.emit("error", { message: "public failure" });
  assert.equal(failedTerminate.worker.terminations, 1);

  const terminateWorker = new FakeWorker();
  terminateWorker.terminateFailure = new Error("private terminate failure");
  const terminateClient = createWorkerSessionClient({
    generation: "generation-1", operations: [], startup, worker: terminateWorker,
  });
  terminateClient.terminate();
  await assert.rejects(terminateClient.ready, /terminated/);

  const valid = {
    generation: "generation-1", operations: [], startup, worker: new FakeWorker(),
  };
  for (const value of [null, [], {}, { ...valid, extra: true }, {
    ...valid, [Symbol("invalid")]: true,
  }]) assert.throws(() => createWorkerSessionClient(value), TypeError);
  for (const generation of [42, "", "x".repeat(129), "bad\0generation"]) {
    assert.throws(() => createWorkerSessionClient({ ...valid, generation }), /generation/);
  }
  for (const operations of [null, [null], [""], ["same", "same"]]) {
    assert.throws(() => createWorkerSessionClient({ ...valid, operations }), /allowlist/);
  }
  for (const value of [null, {}, { ...startup, extra: true },
    { ...startup, buildFingerprint: "invalid" }, { ...startup, manifestSha256: "invalid" }]) {
    assert.throws(() => createWorkerSessionClient({ ...valid, startup: value }),
      /startup|fingerprint|digest/);
  }
  for (const worker of [null, {}, { ...new FakeWorker(), postMessage() {} }]) {
    assert.throws(() => createWorkerSessionClient({ ...valid, worker }), /Worker/);
  }
  const state = fixture();
  await assert.rejects(() => state.client.invoke("missing"), /unavailable/);
  await assert.rejects(() => state.client.invoke("add", null), /array/);
  for (const options of [
    null, [], { extra: true }, { signal: {} }, { timeoutMilliseconds: 1 },
    Object.defineProperty({}, "signal", { enumerable: true, get: () => null }),
  ]) await assert.rejects(() => state.client.invoke("add", [], options), /options|signal/);
});


test("native notifications preserve names and values without releasing the active call", async () => {
  const seen = [];
  const handlerWork = new Promise(() => {});
  const { client, worker } = fixture({ onNotification: value => { seen.push(value); return handlerWork; } });
  worker.emit("message", ready());
  await client.ready;
  const first = client.invoke("add", [20, 22]);
  const arguments_ = [42, "diagnostic", { total: 100 }, Uint8Array.of(1, 2), 9007199254740993n];
  worker.emit("message", { data: {
    protocolVersion: 2, generation: "generation-1", kind: "notification",
    operation: "my-app/custom-event", arguments: arguments_,
  } });
  assert.deepEqual(seen, [{ operation: "my-app/custom-event", arguments: arguments_ }]);
  // The handler's pending work does not hold the call back.
  worker.emit("message", result(1, 42));
  assert.equal(await first, 42);
  client.terminate();
  worker.emit("message", { data: {
    protocolVersion: 2, generation: "generation-1", kind: "notification",
    operation: "late", arguments: [],
  } });
  assert.equal(seen.length, 1);
});

test("notification handlers are optional and their errors remain caller-local", async t => {
  const errors = [];
  const original = globalThis.reportError;
  globalThis.reportError = cause => errors.push(cause);
  t.after(() => { if (original === undefined) delete globalThis.reportError; else globalThis.reportError = original; });
  for (const handler of [undefined, () => { throw new Error("handler failure"); }, async () => { throw new Error("async handler failure"); }]) {
    const { client, worker } = fixture(handler === undefined ? {} : { onNotification: handler });
    worker.emit("message", ready());
    await client.ready;
    const call = client.invoke("add", [20, 22]);
    worker.emit("message", { data: {
      protocolVersion: 2, generation: "generation-1", kind: "notification",
      operation: "notice", arguments: ["hello"],
    } });
    worker.emit("message", result(1, 42));
    assert.equal(await call, 42);
    await Promise.resolve();
    client.terminate();
  }
  assert.deepEqual(errors.map(error => error.message), ["handler failure", "async handler failure"]);
  assert.throws(() => fixture({ onNotification: 42 }), TypeError);
});

test("notification errors use console reporting when reportError is unavailable", async t => {
  const original = globalThis.reportError;
  delete globalThis.reportError;
  t.after(() => { if (original !== undefined) globalThis.reportError = original; });
  const reported = [];
  t.mock.method(console, "error", cause => reported.push(cause));
  const cause = new Error("notification failure");
  const { client, worker } = fixture({ onNotification() { throw cause; } });
  worker.emit("message", ready());
  await client.ready;
  const call = client.invoke("add", [20, 22]);
  worker.emit("message", { data: {
    protocolVersion: 2, generation: "generation-1", kind: "notification",
    operation: "notice", arguments: [],
  } });
  worker.emit("message", result(1, 42));
  assert.equal(await call, 42);
  assert.deepEqual(reported, [cause]);
  client.terminate();
});

test("malformed live notifications fail clearly while stale notifications are ignored", async () => {
  const { client, worker } = fixture();
  worker.emit("message", ready());
  await client.ready;
  const call = client.invoke("add");
  const failed = assert.rejects(call, TypeError);
  worker.emit("message", { data: {
    protocolVersion: 2, generation: "old", kind: "notification", operation: "", arguments: null,
  } });
  assert.equal(worker.terminations, 0);
  worker.emit("message", { data: {
    protocolVersion: 2, generation: "generation-1", kind: "notification", operation: "", arguments: [],
  } });
  await failed;
  assert.equal(worker.terminations, 1);
});

const output = (stream, text, overrides = {}) => ({ data: {
  protocolVersion: 2, generation: "generation-1", kind: "output", stream,
  bytes: new TextEncoder().encode(text), ...overrides,
} });

test("sends the environment override and delivers forwarded output as lines", async () => {
  const lines = [];
  const { client, worker } = fixture({
    environment: { MODE: "page" },
    stderr: line => lines.push(["stderr", line]),
    stdout: line => lines.push(["stdout", line]),
  });
  assert.deepEqual(worker.sent[0].environment, { MODE: "page" });
  worker.emit("message", output("stdout", "booting\nhalf"));
  worker.emit("message", ready());
  await client.ready;
  worker.emit("message", output("stdout", " line\n"));
  worker.emit("message", output("stderr", "partial"));
  assert.deepEqual(lines, [["stdout", "booting"], ["stdout", "half line"]]);

  client.terminate();
  assert.deepEqual(lines.at(-1), ["stderr", "partial"]);
  worker.emit("message", output("stdout", "late\n"));
  assert.equal(lines.length, 3);
});

test("flushes forwarded output once when the session fails and writes to the console by default", async () => {
  const logged = [];
  const originalLog = console.log;
  console.log = line => logged.push(line);
  try {
    const { client, worker } = fixture({ environment: undefined, stdout: null });
    assert.deepEqual(worker.sent[0].environment, {});
    worker.emit("message", output("stdout", "before failure"));
    worker.emit("message", output("stdout", "x", { stream: "stdin" }));
    await assert.rejects(client.ready, /worker output is invalid/);
    client.terminate();
  } finally {
    console.log = originalLog;
  }
  assert.deepEqual(logged, ["before failure"]);
});

test("rejects malformed output messages and output options", async () => {
  for (const message of [
    output("stdout", "x", { bytes: "text" }),
    output("stdout", "x", { extra: true }),
  ]) {
    const { client, worker } = fixture();
    worker.emit("message", message);
    await assert.rejects(client.ready, /worker output/);
  }
  assert.throws(() => fixture({ stdout: "console" }), /worker stdout must be a function/);
  assert.throws(() => fixture({ stderr: 1 }), /worker stderr must be a function/);
  assert.throws(() => fixture({ environment: { MODE: 1 } }), /worker environment values must be strings/);
});
