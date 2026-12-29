// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { observeTask, taskCompleted } from "./host-async-export.mjs";

const names = { status: "status", result: "result", watch: "watch", complete: "complete" };

function createHost(exports) {
  const calls = [], record = name => (...values) => {
    calls.push([name, ...values]);
    return exports[name]?.(...values) ?? 0;
  };
  return {
    calls, crashed: false, pendingExports: new Set(), errors: { takeExportFailure: () => null },
    fail(cause) { this.crashed = true; this.failure = cause; },
    readException: handle => handle === 0 ? null : { typeId: handle, typeName: "App.Error", message: "why", stackTrace: null },
    exports: { status: record("status"), result: record("result"), watch: record("watch"), complete: record("complete") },
  };
}

test("a completed task gives its result and is completed once", async () => {
  const host = createHost({ status: () => 1, result: () => 7 });
  assert.equal(await observeTask(host, "run", names, 5, null, value => value + 1), 8);
  assert.deepEqual(host.calls, [["status", 5], ["result", 5], ["complete", 5]]);
  assert.equal(host.pendingExports.size, 0);
});

test("a task without a result reads none", async () => {
  const host = createHost({ status: () => 1 });
  assert.equal(await observeTask(host, "run", names, 5, null, null), undefined);
  assert.deepEqual(host.calls.map(([name]) => name), ["status", "complete"]);
});

test("a failed task rejects with its exception", async () => {
  const host = createHost({ status: () => 2, complete: () => 9 });
  await assert.rejects(observeTask(host, "run", names, 5, null, null),
    { name: "NetWasmManagedError", message: "why", managedType: 9 });
  assert.equal(host.crashed, false);
});

test("a crash while the task is read ends the session, and the module is not entered again", async () => {
  const cause = new WebAssembly.RuntimeError("unreachable");
  const host = createHost({ status() { throw cause; } });
  await assert.rejects(observeTask(host, "run", names, 5, null, null), error => error === cause);
  assert.equal(host.failure, cause);
  assert.deepEqual(host.calls, [["status", 5]]);
});

test("any other error of a helper leaves the session open", async () => {
  const host = createHost({ status() { throw new Error("other"); } });
  await assert.rejects(observeTask(host, "run", names, 5, null, null), { name: "NetWasmManagedError" });
  assert.equal(host.crashed, false);
});

test("closing the session ends a task that still waits, and a signal ends the caller's wait", async () => {
  const host = createHost({});
  const closed = new Error("closed"), reason = new Error("stop"), controller = new AbortController();
  const waiting = observeTask(host, "run", names, 5, null, null);
  const abandoned = observeTask(host, "run", names, 6, controller.signal, null);
  controller.abort(reason);
  await assert.rejects(abandoned, error => error === reason);
  for (const abort of host.pendingExports) abort(closed);
  await assert.rejects(waiting, error => error === closed);
});

test("a running task is read again only once it says that it has completed, after its code has returned", async () => {
  let status = 0;
  const host = createHost({ status: () => status, result: () => 7 });
  const waiting = observeTask(host, "run", names, 5, null, value => value);
  await new Promise(resolve => setTimeout(resolve, 20));
  assert.deepEqual(host.calls, [["status", 5], ["watch", 5]]);
  status = 1;
  taskCompleted(host)(5);
  assert.equal(host.calls.length, 2);
  assert.equal(await waiting, 7);
  assert.deepEqual(host.calls.slice(2), [["status", 5], ["result", 5], ["complete", 5]]);
  assert.equal(host.watchedTasks.size, 0);
  // A task that nobody waits for any more.
  taskCompleted(host)(5);
  await null;
  assert.equal(host.calls.length, 5);
});

test("a task that completes in a module the engine then stopped is not read", async () => {
  const host = createHost({});
  const waiting = observeTask(host, "run", names, 5, null, null);
  taskCompleted(host)(5);
  host.ended = new WebAssembly.RuntimeError("unreachable");
  await null;
  assert.equal(host.calls.length, 2);
  for (const abort of host.pendingExports) abort(host.ended);
  await assert.rejects(waiting, error => error === host.ended);
});

test("a completion before any task was watched is ignored", async () => {
  const host = createHost({});
  taskCompleted(host)(5);
  await null;
  assert.deepEqual(host.calls, []);
});
