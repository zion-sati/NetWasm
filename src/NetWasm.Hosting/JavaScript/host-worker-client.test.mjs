// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import { createTestProgram, moduleBytes } from "./host-app.test-support.mjs";
import { createWorkerFactory } from "./host-worker-client.mjs";
import { createWorkerFileMounts } from "./worker-file-mounts.mjs";

const turn = () => new Promise(resolve => setTimeout(resolve));

// A page with a worker that the test answers for.
function page({ exports = { add: 2, run: 0 }, fileMounts } = {}) {
  const sent = [];
  const listeners = {};
  let terminated = 0;
  const worker = {
    addEventListener: (type, listener) => { listeners[type] = listener; },
    postMessage: message => { sent.push(structuredClone(message)); },
    terminate: () => { terminated++; },
  };
  const createWorker = createWorkerFactory({ exports, fileMounts, files: ["App.wasm"], startWorker: () => worker });
  const say = data => listeners.message({ data });
  return {
    createWorker, listeners, say, sent, terminated: () => terminated,
    async opened(options) {
      const created = createWorker(options);
      say({ kind: "ready" });
      const client = await created;
      sent.length = 0;
      return client;
    },
  };
}

const described = (message, more) => ({
  category: "hostFailure", detail: null, exitCode: null, managed: null, message, operation: null, remoteStack: null, ...more,
});

test("createWorker() opens the app with the build's files and exports", async () => {
  const { createWorker, say, sent } = page();
  const created = createWorker({ environment: { A: "1" } });
  assert.deepEqual(sent, [{ kind: "open", environment: { A: "1" }, exports: ["add", "run"], files: ["App.wasm"] }]);
  say({ kind: "ready" });
  assert.deepEqual(Object.keys(await created), ["add", "run", "dispose", "terminate"]);
});

test("wrong options fail before a worker starts", async () => {
  const createWorker = createWorkerFactory({ exports: {}, files: [], startWorker: () => assert.fail("started") });
  await assert.rejects(createWorker({ modules: {} }), /createWorker\(\) options: 'modules' is unsupported/u);
  await assert.rejects(createWorker({ stdout: 1 }), /stdout must be a function/u);
  await assert.rejects(createWorker({ environment: { A: 1 } }), /worker environment values must be strings/u);
});

test("each call gets its own answer, in any order", async () => {
  const { opened, say, sent } = page();
  const client = await opened();
  const [sum, run] = [client.add(1, 2), client.run()];
  assert.deepEqual(sent, [
    { kind: "call", id: 1, name: "add", parameters: [1, 2] }, { kind: "call", id: 2, name: "run", parameters: [] }]);
  say({ kind: "result", id: 2, value: "ran" });
  say({ kind: "result", id: 1, value: 3 });
  assert.deepEqual([await sum, await run], [3, "ran"]);
});

test("a failed call rejects with what the worker described", async () => {
  const { opened, say } = page();
  const client = await opened();
  const calls = [client.run(), client.run()];
  const managed = { typeId: 1, typeName: "System.Exception", message: "bad", stackTrace: null };
  say({ kind: "error", id: 1, error: described("bad", { category: "guestFailure", detail: "d", managed, operation: "run", remoteStack: "at x" }) });
  say({ kind: "error", id: 2, error: described("canceled", { category: "cancelled" }) });
  const error = await calls[0].catch(cause => cause);
  assert.deepEqual([error.name, error.message, error.category, error.detail, error.exitCode, error.managed, error.operation, error.remoteStack],
    ["NetWasmWorkerError", "bad", "guestFailure", "d", null, managed, "run", "at x"]);
  await assert.rejects(calls[1], { name: "AbortError", message: "canceled" });
});

test("a signal ends the wait for a call, not the call", async () => {
  const { opened, say, sent } = page();
  const client = await opened();
  const stop = new AbortController();
  const call = client.add(1, 2, { signal: stop.signal });
  stop.abort(new Error("enough"));
  await assert.rejects(call, /enough/u);
  say({ kind: "result", id: 1, value: 3 });
  await assert.rejects(client.run({ signal: stop.signal }), /enough/u);
  assert.equal(sent.length, 1);

  const later = new AbortController();
  const answered = client.run({ signal: later.signal });
  say({ kind: "result", id: 2, value: "ran" });
  assert.equal(await answered, "ran");
  later.abort();
});

test("a call that cannot be sent fails alone", async () => {
  const { opened, sent } = page();
  const client = await opened();
  await assert.rejects(client.add(() => {}, 1), { name: "DataCloneError" });
  for (const wrong of [3, { signal: 1 }, { other: 1 }]) await assert.rejects(client.run(wrong), TypeError);
  assert.equal(sent.length, 0);
  const call = client.run({});
  assert.equal(sent.length, 1);
  client.terminate();
  await assert.rejects(call, /terminated/u);
});

test("output and notifications reach the page's functions", async context => {
  const seen = [];
  const { opened, say } = page();
  await opened({ onNotification: value => seen.push(value), stderr: line => seen.push(`err ${line}`), stdout: line => seen.push(`out ${line}`) });
  say({ kind: "line", stream: "stdout", text: "a" });
  say({ kind: "line", stream: "stderr", text: "b" });
  say({ kind: "notification", operation: "progress", arguments: [1] });
  assert.deepEqual(seen, ["out a", "err b", { operation: "progress", arguments: [1] }]);

  const log = context.mock.method(console, "log", () => {});
  const error = context.mock.method(console, "error", () => {});
  const silent = page();
  await silent.opened();
  silent.say({ kind: "line", stream: "stdout", text: "c" });
  silent.say({ kind: "line", stream: "stderr", text: "d" });
  silent.say({ kind: "notification", operation: "progress", arguments: [] });
  assert.deepEqual([log.mock.calls[0].arguments, error.mock.calls[0].arguments], [["c"], ["d"]]);
});

test("dispose() lets the calls finish and refuses new ones", async () => {
  const { opened, say, sent, terminated } = page();
  const client = await opened();
  const call = client.run();
  const disposed = client.dispose();
  assert.equal(client.dispose(), disposed);
  assert.deepEqual(sent.at(-1), { kind: "close" });
  await assert.rejects(client.run(), /was disposed/u);
  say({ kind: "result", id: 1, value: 1 });
  assert.equal(await call, 1);
  assert.equal(terminated(), 0);
  say({ kind: "closed" });
  await disposed;
  assert.equal(terminated(), 1);
  client.terminate();
  assert.equal(terminated(), 1);
});

test("terminate() rejects what waits, and dispose() after it is done at once", async () => {
  const { opened, say, terminated } = page();
  const client = await opened();
  const calls = [client.run(), client.dispose()];
  client.terminate();
  for (const call of calls) await assert.rejects(call, /was terminated/u);
  say({ kind: "result", id: 1, value: 1 });
  assert.equal(terminated(), 1);
  const second = await page().opened();
  second.terminate();
  await second.dispose();
});

test("a session that ends says why, to every call and to dispose()", async () => {
  const { opened, say, listeners, terminated } = page();
  const client = await opened();
  const call = client.run();
  say({ kind: "error", id: null, error: described("The program ended with exit code 3", { exitCode: 3 }) });
  listeners.error({ message: "too late" });
  const error = await call.catch(cause => cause);
  assert.deepEqual([error.exitCode, terminated()], [3, 1]);
  await assert.rejects(client.run(), cause => cause === error);
  await assert.rejects(client.dispose(), cause => cause === error);
});

test("a worker that cannot start or be understood fails", async () => {
  for (const [type, event, message] of [
    ["error", { message: "Uncaught SyntaxError" }, /Uncaught SyntaxError/u],
    ["error", {}, /could not be started/u],
    ["messageerror", {}, /could not read a message/u]]) {
    const { createWorker, listeners } = page();
    const created = createWorker();
    listeners[type](event);
    await assert.rejects(created, message);
  }
});

test("a client keeps its worker's file mounts until it ends", async () => {
  const fileMounts = createWorkerFileMounts();
  const { opened, say, sent } = page({ fileMounts });
  const client = await opened();
  const mounted = fileMounts.mount("/a", "blob");
  await turn();
  assert.deepEqual(sent, [{ kind: "files", id: 1, name: "mount", parameters: ["/a", "blob", undefined] }]);
  say({ kind: "result", id: 1 });
  await mounted;
  client.terminate();
  await fileMounts.unmount("/a");
  assert.equal(sent.length, 1);

  const refusing = page({ fileMounts: { attach: async () => { throw new Error("no room"); } } });
  await assert.rejects(refusing.opened(), /no room/u);
  assert.equal(refusing.terminated(), 1);
});

for (const entry of ["host-worker-browser.mjs", "host-worker-hot-reload.mjs"]) test(`a page and its worker run a program together: ${entry}`, async context => {
  const inWorker = {};
  const toPage = {};
  context.mock.method(globalThis, "fetch", async url => {
    assert.equal(url, "https://example.test/App.wasm");
    return new Response(moduleBytes);
  });
  globalThis.addEventListener = (type, listener) => { inWorker[type] = listener; };
  globalThis.dispatchEvent = event => { inWorker[event.type]?.(event); };
  globalThis.postMessage = (message, moved) => {
    const data = structuredClone(message, { transfer: moved });
    queueMicrotask(() => toPage.message({ data }));
  };
  context.after(() => { delete globalThis.addEventListener; delete globalThis.dispatchEvent; delete globalThis.postMessage; });
  let notify;
  const modules = { app: { createWorkerImports(tell) { notify = tell; return {}; } } };
  // The host of a hot-reload build listens for edits as it loads.
  const { startHostWorker } = await import(`./${entry}`);
  startHostWorker({
    arguments: [], baseUrl: "https://example.test/App.worker.mjs", environment: [], fileMounts: { hostFiles: undefined }, modules,
    program: createTestProgram({ call: value => { notify("progress", [value]); return value * 2; } }),
  });
  const seen = [];
  const createWorker = createWorkerFactory({
    exports: { call: 1 },
    files: [{ name: "App.wasm", kind: "program", sha256: createHash("sha256").update(moduleBytes).digest("hex") }],
    startWorker: () => ({
      addEventListener: (type, listener) => { toPage[type] = listener; },
      postMessage: message => { const data = structuredClone(message); queueMicrotask(() => inWorker.message({ data })); },
      terminate() {},
    }),
  });
  const client = await createWorker({ onNotification: ({ arguments: [value] }) => seen.push(value) });
  assert.deepEqual([await client.call(21), seen], [42, [21]]);
  const edit = { pending: [] };
  inWorker["netwasm-hot-reload-hosts"]?.(edit);
  await Promise.all(edit.pending);
  assert.equal(edit.pending.length, entry === "host-worker-hot-reload.mjs" ? 1 : 0);
  inWorker.messageerror();
  await assert.rejects(client.call(1), /could not read a message of its page/u);
});
