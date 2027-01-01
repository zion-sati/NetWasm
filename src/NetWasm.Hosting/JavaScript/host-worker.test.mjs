// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createHostWorker } from "./host-worker.mjs";
import { describeWorkerError } from "./host-worker-error-description.mjs";
import { createPostingNotifier } from "./host-worker-notifier.mjs";
import { NetWasmExitError, NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";

const turn = () => new Promise(resolve => setTimeout(resolve));

// A worker whose app has `functions`, and what it posted.
async function opened(functions = {}, { close = async () => {}, files } = {}) {
  const failure = Promise.withResolvers();
  const posted = [];
  const moved = [];
  let given;
  const worker = createHostWorker({
    files,
    openPage: async request => {
      given = request;
      return { ...functions, close, failure: failure.promise };
    },
    post: (message, buffers) => { posted.push(message); moved.push(buffers ?? []); },
  });
  await worker.receive({ kind: "open", environment: { A: "1" }, exports: ["run"], files: ["App.wasm"] });
  assert.deepEqual(posted.splice(0), [{ kind: "ready" }]);
  moved.length = 0;
  return { fail: failure.resolve, given, moved, posted, worker };
}

test("the app is opened with what the page sent, and its output goes to the page", async () => {
  const { given: { exports, files, options }, posted } = await opened();
  assert.deepEqual([exports, files, options.environment], [["run"], ["App.wasm"], { A: "1" }]);
  options.stdout("one");
  options.stderr("two");
  assert.deepEqual(posted, [
    { kind: "line", stream: "stdout", text: "one" },
    { kind: "line", stream: "stderr", text: "two" },
  ]);
});

test("calls run concurrently, and each gets its own answer", async () => {
  const gate = Promise.withResolvers();
  const { posted, worker } = await opened({ add: (a, b) => a + b, wait: () => gate.promise });
  const waiting = worker.receive({ kind: "call", id: 1, name: "wait", parameters: [] });
  await worker.receive({ kind: "call", id: 2, name: "add", parameters: [3, 4] });
  assert.deepEqual(posted, [{ kind: "result", id: 2, value: 7 }]);
  gate.resolve("late");
  await waiting;
  assert.deepEqual(posted[1], { kind: "result", id: 1, value: "late" });
});

test("a returned array moves to the page, unless it is a part of a larger one", async () => {
  const whole = Uint8Array.of(1, 2);
  const { moved, worker } = await opened({ part: () => new Uint8Array(whole.buffer, 1), whole: () => whole });
  await worker.receive({ kind: "call", id: 1, name: "whole", parameters: [] });
  await worker.receive({ kind: "call", id: 2, name: "part", parameters: [] });
  assert.deepEqual([moved[0][0] === whole.buffer, moved[1]], [true, []]);
});

test("the page's files reach the program's file mounts", async () => {
  const seen = [];
  const { posted, worker } = await opened({}, { files: { mount: (...parameters) => { seen.push(parameters); } } });
  await worker.receive({ kind: "files", id: 5, name: "mount", parameters: ["/a", "blob"] });
  assert.deepEqual([seen, posted], [[["/a", "blob"]], [{ kind: "result", id: 5, value: undefined }]]);
});

test("a worker closes its files after its app and before it says so", async () => {
  const order = [];
  const files = { close: () => { order.push("files"); } };
  const { posted, worker } = await opened({}, { close: async () => { order.push("app"); }, files });
  await worker.receive({ kind: "close" });
  assert.deepEqual([order, posted], [["app", "files"], [{ kind: "closed" }]]);

  // An app that fails to close keeps no file locked, and files that fail to close fail the worker's end.
  order.length = 0;
  const broken = await opened({}, { close: async () => { throw new Error("app"); }, files });
  await broken.worker.receive({ kind: "close" });
  assert.deepEqual([order, broken.posted.map(({ kind, error }) => [kind, error.message])], [["files"], [["error", "app"]]]);
  const full = await opened({}, { files: { close() { throw new Error("full"); } } });
  await full.worker.receive({ kind: "close" });
  assert.deepEqual(full.posted.map(({ kind, error }) => [kind, error.message]), [["error", "full"]]);
});

test("a call that fails, or whose result cannot be sent, fails alone", async () => {
  const { posted, worker } = await opened({ fail() { throw new RangeError("too far"); }, ok: () => 1 });
  await worker.receive({ kind: "call", id: 1, name: "fail", parameters: [] });
  await worker.receive({ kind: "call", id: 2, name: "ok", parameters: [] });
  assert.deepEqual([posted[0].kind, posted[0].id, posted[0].error.message, posted[0].error.operation], ["error", 1, "too far", "fail"]);
  assert.deepEqual(posted[1], { kind: "result", id: 2, value: 1 });

  const refused = [];
  const uncloneable = createHostWorker({
    openPage: async () => ({ give: () => () => {}, failure: new Promise(() => {}) }),
    post: message => { refused.push(structuredClone(message)); },
  });
  await uncloneable.receive({ kind: "open" });
  await uncloneable.receive({ kind: "call", id: 1, name: "give", parameters: [] });
  assert.deepEqual([refused[1].id, /could not be cloned/u.test(refused[1].error.message)], [1, true]);
});

test("closing waits for the calls, then closes the app", async () => {
  const gate = Promise.withResolvers();
  const { posted, worker } = await opened({ wait: () => gate.promise }, { close: async () => { posted.push("app closed"); } });
  const waiting = worker.receive({ kind: "call", id: 1, name: "wait", parameters: [] });
  await worker.receive({ kind: "close" });
  assert.deepEqual(posted, []);
  gate.resolve(1);
  await waiting;
  assert.deepEqual(posted, [{ kind: "result", id: 1, value: 1 }, "app closed", { kind: "closed" }]);
});

test("an app that cannot open, close or go on tells the page", async () => {
  const messages = [];
  const broken = createHostWorker({ openPage: async () => { throw new Error("no program"); }, post: message => messages.push(message) });
  await broken.receive({ kind: "open" });
  broken.fail(new Error("unreadable"), "message");
  assert.deepEqual(messages.map(({ id, error }) => [id, error.category, error.message, error.operation]), [
    [null, "startupFailure", "no program", "startup"], [null, "hostFailure", "unreadable", "message"]]);

  const closing = await opened({}, { close: async () => { throw new Error("not released"); } });
  await closing.worker.receive({ kind: "close" });
  assert.deepEqual([closing.posted[0].id, closing.posted[0].error.message, closing.posted[0].error.operation], [null, "not released", "close"]);

  const crashed = await opened();
  crashed.fail(new NetWasmHostError("session failed", { cause: new WebAssembly.RuntimeError("unreachable") }));
  await turn();
  assert.deepEqual([crashed.posted[0].id, crashed.posted[0].error.operation], [null, "session"]);
  const ended = await opened();
  ended.fail(null);
  await turn();
  assert.deepEqual(ended.posted, []);
});

test("an error is described with its kind, its first cause and every stack", () => {
  const kinds = [
    [new DOMException("stopped", "AbortError"), "cancelled"],
    [new WebAssembly.RuntimeError("unreachable"), "trap"],
    [new Error("other"), "hostFailure"],
  ];
  for (const [error, category] of kinds) assert.equal(describeWorkerError(error, "run").category, category);
  const managed = { typeId: 7, typeName: "System.FormatException", message: "bad", stackTrace: "at A" };
  const guest = describeWorkerError(new NetWasmManagedError("run", { managed }), "run");
  assert.deepEqual([guest.category, guest.managed, guest.message], ["guestFailure", managed, "bad"]);

  const nested = new NetWasmHostError("closed", { cause: new NetWasmExitError(3) });
  const exit = describeWorkerError(nested, "run");
  assert.deepEqual([exit.exitCode, exit.detail, exit.message], [3, "NetWasmHostError: The program ended with exit code 3", "closed"]);
  assert.equal(exit.remoteStack, `${nested.stack}\ncaused by ${nested.cause.stack}`);

  const thrown = describeWorkerError("text", "run");
  assert.deepEqual([thrown.message, thrown.managed, thrown.exitCode], ["text", null, null]);
  const loop = new Error("loop");
  loop.cause = loop;
  loop.stack = undefined;
  assert.equal(describeWorkerError(loop, "run").remoteStack, null);
  const silent = describeWorkerError(Object.assign(new Error(""), { name: " ", stack: "" }), null);
  assert.deepEqual([silent.operation, silent.detail], [null, null]);
});

test("a notification is posted at once", () => {
  const posted = [];
  const notify = createPostingNotifier(message => posted.push(message));
  notify("progress", [1]);
  notify("done");
  assert.deepEqual(posted, [
    { kind: "notification", operation: "progress", arguments: [1] },
    { kind: "notification", operation: "done", arguments: [] },
  ]);
  for (const wrong of [[1], [""], ["a", "b"]]) assert.throws(() => notify(...wrong), /requires a name and argument array/u);
  const uncloneable = createPostingNotifier(structuredClone);
  assert.throws(() => uncloneable("progress", [() => {}]), { name: "DataCloneError" });
});
