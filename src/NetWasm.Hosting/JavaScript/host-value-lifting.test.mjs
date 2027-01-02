// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { liftArray32, liftArray64, liftNullable, liftObject, liftString, liftView32, liftView64, takeHandle } from "./host-value-lifting.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";

test("a string is read at its layout's offsets, and null is null", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const view = new DataView(memory.buffer);
  view.setInt32(36, 2, true);
  view.setUint16(40, 0x48, true);
  view.setUint16(42, 0x69, true);
  assert.equal(liftString({ memory }, 32, 4, 8), "Hi");
  assert.equal(liftString({ memory }, 0, 4, 8), null);
});

test("a string is read whole at any length and address", () => {
  const memory = new WebAssembly.Memory({ initial: 2 });
  const view = new DataView(memory.buffer);
  const text = "ab\u20ac".repeat(6_000);
  for (const address of [32, 33]) {
    view.setInt32(address + 4, text.length, true);
    for (let index = 0; index < text.length; index++) view.setUint16(address + 8 + index * 2, text.charCodeAt(index), true);
    assert.equal(liftString({ memory }, address, 4, 8), text);
  }
});

test("a string that runs past the end of memory is refused", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  new DataView(memory.buffer).setInt32(36, 0x7fff_ffff, true);
  assert.throws(() => liftString({ memory }, 32, 4, 8), { message: "managed string is outside linear memory" });
  assert.throws(() => liftString({ memory }, 65_532, 4, 8), { message: "managed string is outside linear memory" });
});

test("an object is the value its handle stands for, and null is null", () => {
  const handles = createInteropHandleTable();
  const value = {};
  const handle = handles.acquire(value);
  assert.equal(liftObject({ handles }, handle), value);
  assert.equal(liftObject({ handles }, 0), null);
  handles.release(handle);
  assert.throws(() => liftObject({ handles }, handle), { message: `stale NetWasm handle ${handle}` });
});

test("a handle's value is taken once", () => {
  const handles = createInteropHandleTable();
  const handle = handles.acquire("text");
  assert.equal(takeHandle({ handles }, handle), "text");
  assert.equal(handles.count, 0);
  assert.equal(takeHandle({ handles }, 0), null);
});

test("a nullable is read behind its flag", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const read = (view, address) => view.getInt32(address, true);
  new DataView(memory.buffer).setInt32(24, 7, true);
  assert.equal(liftNullable({ memory }, 16, read), null);
  new DataView(memory.buffer).setInt32(16, 1, true);
  assert.equal(liftNullable({ memory }, 16, read), 7);
});

const pointers = [
  [liftArray32, liftView32, (view, address) => view.setUint32(40, address, true)],
  [liftArray64, liftView64, (view, address) => view.setBigUint64(40, BigInt(address), true)],
];

for (const [liftArray, liftView, writePointer] of pointers) {
  const elements = (length, address) => {
    const memory = new WebAssembly.Memory({ initial: 1 });
    const view = new DataView(memory.buffer);
    view.setInt32(36, length, true);
    writePointer(view, address);
    return memory;
  };

  test(`${liftArray.name} copies the array's elements, and null is null`, () => {
    const memory = elements(3, 100);
    const guest = new Int16Array(memory.buffer, 100, 3);
    guest.set([1, -2, 3]);
    const copy = liftArray({ memory }, 32, 4, 8, Int16Array);
    guest[0] = 9;
    assert.deepEqual(copy, Int16Array.of(1, -2, 3));
    assert.equal(liftArray({ memory }, 0, 4, 8, Int16Array), null);
    assert.deepEqual(liftArray({ memory: elements(0, 0) }, 32, 4, 8, Int16Array), new Int16Array());
  });

  test(`${liftView.name} shares the span's elements`, () => {
    const memory = elements(2, 104);
    const view = liftView({ memory }, 32, 4, 8, Float64Array);
    view[1] = 2.5;
    assert.equal(new DataView(memory.buffer).getFloat64(112, true), 2.5);
    assert.equal(view.length, 2);
    assert.equal(liftView({ memory: elements(0, 0xffff_ffff) }, 32, 4, 8, Float64Array).length, 0);
  });

  test(`${liftArray.name} and ${liftView.name} refuse elements that are not inside memory`, () => {
    for (const [length, address] of [[-1, 100], [5, 65_530]]) {
      const host = { memory: elements(length, address) };
      assert.throws(() => liftArray(host, 32, 4, 8, Int16Array), { message: "managed array is outside linear memory" });
      assert.throws(() => liftView(host, 32, 4, 8, Int16Array), { message: "managed span is outside linear memory" });
    }
    assert.throws(() => liftView({ memory: elements(1, 101) }, 32, 4, 8, Int16Array),
      { message: "managed span is not aligned to its element size" });
  });
}
