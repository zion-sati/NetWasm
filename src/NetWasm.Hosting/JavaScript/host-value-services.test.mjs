// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pendingManagedError } from "./host-error-services.mjs";
import { createManagedValues, managedValues } from "./host-managed-values.mjs";
import * as services from "./host-value-services.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";

function createHost() {
  const handles = createInteropHandleTable();
  return { handles, errors: createJavaScriptErrorChannel(handles), memory: new WebAssembly.Memory({ initial: 1 }) };
}

test("a value's kind is CoreLib's number for it", () => {
  const host = createHost();
  const kind = services.valueKind(host);
  const object = services.makeManagedObject(host)(5n), error = services.makeManagedError(host)("why", 6n);
  assert.deepEqual([kind(0), kind(object), kind(error)], [0, 8, 9]);
  for (const [value, expected] of [
    [undefined, 0], [true, 1], [1, 2], [1n, 3], ["text", 4], [new Date(), 5], [new TypeError(), 6], [[], 7],
    [new Uint8Array(), 10], [new Int32Array(), 11], [new Float64Array(), 12], [{}, 13], [test, 13], [Symbol(), 13],
    [new Int8Array(), 13],
  ]) {
    assert.equal(kind(host.handles.acquire(value)), expected, String(expected));
  }
});

test("a value is read as the type managed code asks for", () => {
  const host = createHost();
  const read = (service, value, ...rest) => services[service](host)(host.handles.acquire(value), ...rest);
  assert.equal(read("valueNumber", 1.5), 1.5);
  assert.equal(read("valueNumber", new Date(7)), 7);
  assert.equal(read("valueBigInt", 2n ** 63n), -(2n ** 63n));
  assert.equal(read("valueString", 12), "12");
  assert.equal(read("valueMessage", new TypeError("why")), "TypeError: why");
  assert.equal(read("readValue", "text"), "text");
  assert.equal(read("valueLength", [1, 2]), 2);
  assert.equal(host.handles.get(read("valueElement", [1, "two"], 1)), "two");
  assert.equal(read("valueElement", [undefined], 0), 0);
});

test("managed code makes a value and its handle", () => {
  const host = createHost();
  const value = (service, ...given) => host.handles.get(services[service](host)(...given));
  assert.equal(value("makeValue", false), false);
  assert.equal(services.makeValue(host)(null), 0);
  assert.deepEqual(value("makeDate", 7), new Date(7));
  assert.deepEqual(value("makeArray", 2), [null, null]);
});

test("a held value is copied and released by handle, and 0 is null", () => {
  const host = createHost(), value = {};
  const first = host.handles.acquire(value), second = services.copyValue(host)(first);
  services.releaseValue(host)(first);
  assert.equal(host.handles.get(second), value);
  assert.equal(services.copyValue(host)(0), 0);
  services.releaseValue(host)(0);
  assert.equal(host.handles.count, 1);
});

test("an element's handle ends when its array has it", () => {
  const host = createHost();
  const array = services.makeArray(host)(2);
  services.setValueElement(host)(array, 1, host.handles.acquire("text"));
  services.setValueElement(host)(array, 0, 0);
  assert.deepEqual(host.handles.get(array), [null, "text"]);
  assert.equal(host.handles.count, 1);
});

test("a managed object and exception come back as they were", () => {
  const host = createHost();
  const object = services.makeManagedObject(host)(5n), error = services.makeManagedError(host)("why", 6n);
  assert.deepEqual([services.valueManaged(host)(object), services.valueManaged(host)(error)], [5n, 6n]);
  assert.equal(String(host.handles.get(object)), "[object ManagedObject]");
  assert.equal(String(host.handles.get(error)), "ManagedError: why");
});

test("a failed import's managed exception is known by its handle", () => {
  const host = createHost();
  const pending = pendingManagedError(host);
  assert.equal(pending(), 0n);
  const error = host.handles.get(services.makeManagedError(host)("why", 6n));
  assert.equal(pending(), 0n);
  host.errors.captureThrow(error);
  assert.equal(pending(), 6n);
  // One that another instance gave has no handle here.
  assert.equal(createManagedValues(host.handles).errorHandle(error), 0n);
});

test("a memory view reads the program's memory, and its array is freed once it is disposed", () => {
  const host = createHost();
  new Int32Array(host.memory.buffer, 64, 2).set([1, 2]);
  const view = host.handles.get(services.makeMemoryView(host)(9n, 64, 2, 4));
  assert.deepEqual(view.slice(), Int32Array.of(1, 2));
  assert.equal(services.takeCollected(host)(), 0n);
  view.dispose();
  assert.deepEqual([services.takeCollected(host)(), services.takeCollected(host)()], [9n, 0n]);
});

test("the managed handle of a value JavaScript collected is freed", () => {
  const handles = createInteropHandleTable(), registered = [];
  let collect;
  const values = createManagedValues(handles, class {
    constructor(action) { collect = action; }
    register(value, handle, token) { registered.push([value, handle, token]); }
    unregister(token) { registered.splice(registered.findIndex(([, , each]) => each === token), 1); }
  });
  values.giveObject(5n);
  let dispose;
  values.giveDisposable(release => { dispose = release; return {}; }, 6n);
  assert.deepEqual(registered.map(([, handle]) => handle), [5n, 6n]);
  dispose();
  assert.deepEqual(registered.map(([, handle]) => handle), [5n]);
  collect(5n);
  assert.deepEqual([values.takeCollected(), values.takeCollected(), values.takeCollected()], [5n, 6n, 0n]);
});

test("without a FinalizationRegistry a managed value stays", () => {
  const values = createManagedValues(createInteropHandleTable(), null);
  values.giveObject(5n);
  let dispose;
  values.giveDisposable(release => { dispose = release; return {}; }, 6n);
  dispose();
  assert.deepEqual([values.takeCollected(), values.takeCollected()], [6n, 0n]);
});

test("an instance has one set of managed values", () => {
  const host = createHost();
  assert.equal(managedValues(host), managedValues(host));
});
