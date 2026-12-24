// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createErrorServices } from "./host-error-services.mjs";
import { createStringServices } from "./host-string-services.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";

function create() {
  const host = { handles: createInteropHandleTable(), memory: new WebAssembly.Memory({ initial: 1 }), errors: { services: { error_take: () => 0 } } };
  return { host, strings: createStringServices(host, 4, 8), view: new DataView(host.memory.buffer) };
}

test("a string's length and code units are copied into a string of that length", () => {
  const { host, strings, view } = create();
  const text = "a\u00e9\ud83d\ude00", handle = host.handles.acquire(text);
  assert.equal(strings.interop_string_length(handle), 4);
  // An even and an odd address take the two ways to copy.
  for (const address of [64, 129]) {
    view.setInt32(address + 4, 4, true);
    assert.equal(strings.interop_copy_string_utf16(handle, address), 0);
    assert.deepEqual([0, 1, 2, 3].map(index => view.getUint16(address + 8 + index * 2, true)), [...Array(4).keys()].map(i => text.charCodeAt(i)));
  }
});

test("a copy that does not fit its destination is refused", () => {
  const { host, strings, view } = create();
  const handle = host.handles.acquire("abcd");
  view.setInt32(68, 3, true);
  assert.equal(strings.interop_copy_string_utf16(handle, 64), 1);
  assert.equal(strings.interop_copy_string_utf16(handle, 0), 1);
  assert.equal(strings.interop_copy_string_utf16(handle, 65536 - 12), 1);
});

test("a handle that is no string or no handle is answered, not thrown", () => {
  const { host, strings } = create();
  const object = host.handles.acquire({});
  for (const handle of [object, 999]) {
    assert.equal(strings.interop_string_length(handle), -1);
    assert.equal(strings.interop_copy_string_utf16(handle, 64), 1);
  }
  strings.interop_release_handle(object);
  assert.throws(() => host.handles.get(object));
  strings.interop_release_handle(999);
});

test("a held value is copied and released by handle, and 0 is null", () => {
  const { host } = create(), value = {};
  const services = createErrorServices(host);
  const first = host.handles.acquire(value), second = services.value_copy(first);
  services.value_release(first);
  assert.equal(host.handles.get(second), value);
  assert.equal(services.value_copy(0), 0);
  services.value_release(0);
  assert.equal(services.error_pending_managed(), 0n);
  assert.equal(services.error_take(), 0);
});
