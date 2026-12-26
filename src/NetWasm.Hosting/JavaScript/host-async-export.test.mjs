// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { observeTask } from "./host-async-export.mjs";

const names = { status: "status", result: "result", complete: "complete" };

function createHost(exports) {
  const calls = [], record = name => (...values) => {
    calls.push([name, ...values]);
    return exports[name]?.(...values) ?? 0;
  };
  return {
    calls, crashed: false, pendingExports: new Set(), errors: { takeExportFailure: () => null },
    fail(cause) { this.crashed = true; this.failure = cause; },
    readException: handle => handle === 0 ? null : { typeId: handle, typeName: "App.Error", message: "why", stackTrace: null },
    exports: { status: record("status"), result: record("result"), complete: record("complete") },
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
