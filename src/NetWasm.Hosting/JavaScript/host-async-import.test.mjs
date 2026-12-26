// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import {
  settleArray32, settleArray64, settleHandle, settleNullable, settleObject, settleScalar, settleVoid, startAsyncImport,
} from "./host-async-import.mjs";
import { toNumbers } from "./host-number-arrays.mjs";
import { checkString } from "./host-value-checking.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";
import { lowerI32 } from "./interop-scalar-lowering.mjs";

const names = { resolve: "yes", reject: "no", cancel: "stop" };

// A host whose completion exports record their calls, with the handles' values read as the managed side would.
function createHost({ yes = () => {}, native_alloc } = {}) {
  const calls = [], failures = [], handles = createInteropHandleTable();
  const errors = createJavaScriptErrorChannel(handles);
  return {
    calls, failures, handles, errors, pendingImports: new Map(), memory: new WebAssembly.Memory({ initial: 1 }),
    exports: {
      yes(...values) { calls.push(["yes", ...values]); yes(handles, ...values); },
      no(task) { calls.push(["no", task, errors.services.error_pending_message()]); },
      stop(task) { calls.push(["stop", task]); },
      native_alloc,
    },
    deliver(action) { try { action(); } catch (cause) { failures.push(cause); } },
  };
}

async function run(host, promise, settle) {
  startAsyncImport(host, 5, promise, names, settle);
  assert.equal(host.pendingImports.size, 1);
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(host.pendingImports.size, 0);
  return host.calls;
}

test("a fulfilled promise resolves its task, once", async () => {
  assert.deepEqual(await run(createHost(), Promise.resolve("ignored"), settleVoid), [["yes", 5]]);
  assert.deepEqual(await run(createHost(), Promise.resolve(7), settleScalar(lowerI32)), [["yes", 5, 7]]);
  assert.deepEqual(await run(createHost(), 7, settleScalar(lowerI32)), [["yes", 5, 7]]);
});

test("a rejected promise rejects its task with the reason", async () => {
  assert.deepEqual(await run(createHost(), Promise.reject(new Error("why")), settleVoid), [["no", 5, "Error: why"]]);
  assert.deepEqual(await run(createHost(), Promise.reject(null), settleVoid), [["no", 5, "Error"]]);
});

test("a value the result cannot take rejects the task with the conversion's error", async () => {
  const [[name, task, message]] = await run(createHost(), Promise.resolve("7"), settleScalar(lowerI32));
  assert.deepEqual([name, task], ["no", 5]);
  assert.match(message, /i32 value is outside its range/u);
});

test("a nullable crosses as whether it has a value, and the value", async () => {
  assert.deepEqual(await run(createHost(), Promise.resolve(7), settleNullable(lowerI32)), [["yes", 5, 1, 7]]);
  assert.deepEqual(await run(createHost(), Promise.resolve(null), settleNullable(lowerI32)), [["yes", 5, 0, 0]]);
  assert.deepEqual(await run(createHost(), Promise.resolve(), settleNullable(lowerI32)), [["yes", 5, 0, 0]]);
});

test("a string's handle lives until the resolve export returns", async () => {
  let seen;
  const host = createHost({ yes(handles, _task, handle) { seen = handles.get(handle); } });
  await run(host, Promise.resolve("text"), settleHandle(checkString));
  assert.equal(seen, "text");
  assert.equal(host.handles.count, 0);
  assert.deepEqual(await run(createHost(), Promise.resolve(), settleHandle(checkString)), [["yes", 5, 0]]);
});

test("an object's handle passes to the managed side unless the resolve export fails", async () => {
  const value = {};
  const host = createHost();
  const [[, , handle]] = await run(host, Promise.resolve(value), settleObject);
  assert.equal(host.handles.get(handle), value);
  const cause = new Error("trap");
  const failing = createHost({ yes() { throw cause; } });
  await run(failing, Promise.resolve(value), settleObject);
  assert.equal(failing.handles.count, 0);
  assert.deepEqual(failing.failures, [cause]);
  await run(failing, Promise.resolve(null), settleObject);
});

test("a number array crosses as a staged block and a length", async () => {
  for (const [settle, block, size] of [[settleArray32, 64, 4], [settleArray64, 64n, 4n]]) {
    const host = createHost({ native_alloc(value) { assert.equal(value, size); return block; } });
    assert.deepEqual(await run(host, Promise.resolve([1, 2]), settle(toNumbers, Int16Array)), [["yes", 5, block, 2]]);
    assert.deepEqual([...new Int16Array(host.memory.buffer, 64, 2)], [1, 2]);
  }
});

test("a task whose session closed is not completed", async () => {
  const host = createHost();
  startAsyncImport(host, 5, Promise.resolve(), names, settleVoid);
  for (const cancel of host.pendingImports.values()) cancel();
  host.pendingImports.clear();
  await new Promise(resolve => setImmediate(resolve));
  assert.deepEqual(host.calls, [["stop", 5]]);
});
