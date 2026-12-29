// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { interopHandles } from "./host-interop-handles.mjs";
import { copyString, releaseInteropHandle, stringLength } from "./host-string-services.mjs";

function create() {
  const host = { memory: new WebAssembly.Memory({ initial: 1 }), stringLengthOffset: 4, stringDataOffset: 8 };
  const strings = { length: stringLength(host), copy: copyString(host), release: releaseInteropHandle(host) };
  return { handles: interopHandles(host), strings, view: new DataView(host.memory.buffer) };
}

test("a string's length and code units are copied into a string of that length", () => {
  const { handles, strings, view } = create();
  const text = "a\u00e9\ud83d\ude00", handle = handles.acquire(text);
  assert.equal(strings.length(handle), 4);
  // An even and an odd address take the two ways to copy.
  for (const address of [64, 129]) {
    view.setInt32(address + 4, 4, true);
    assert.equal(strings.copy(handle, address), 0);
    assert.deepEqual([0, 1, 2, 3].map(index => view.getUint16(address + 8 + index * 2, true)), [...Array(4).keys()].map(i => text.charCodeAt(i)));
  }
});

test("a copy that does not fit its destination is refused", () => {
  const { handles, strings, view } = create();
  const handle = handles.acquire("abcd");
  view.setInt32(68, 3, true);
  assert.equal(strings.copy(handle, 64), 1);
  assert.equal(strings.copy(handle, 0), 1);
  assert.equal(strings.copy(handle, 65536 - 12), 1);
});

test("a handle that is no string or no handle is answered, not thrown", () => {
  const { handles, strings } = create();
  const object = handles.acquire({});
  for (const handle of [object, 999]) {
    assert.equal(strings.length(handle), -1);
    assert.equal(strings.copy(handle, 64), 1);
  }
  strings.release(object);
  assert.throws(() => handles.get(object));
  strings.release(999);
});
