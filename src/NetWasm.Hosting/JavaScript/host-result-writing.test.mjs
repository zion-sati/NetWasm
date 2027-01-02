// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import {
  writeArray32, writeArray64, writeF32, writeF64, writeHandle, writeI32, writeI64, writeNullable,
} from "./host-result-writing.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";

function createHost(allocate) {
  const memory = new WebAssembly.Memory({ initial: 1 });
  return {
    memory, handles: createInteropHandleTable(),
    exports: { native_alloc: size => allocate(size, memory) },
    get view() { return new DataView(memory.buffer); },
  };
}

test("numbers are written at their width, little-endian", () => {
  const host = createHost();
  writeI32(host, 16, -2);
  writeI64(host, 24, -3n);
  writeF32(host, 32, 0.5);
  writeF64(host, 40, 0.1);
  assert.deepEqual([host.view.getInt32(16, true), host.view.getBigInt64(24, true),
    host.view.getFloat32(32, true), host.view.getFloat64(40, true)], [-2, -3n, 0.5, 0.1]);
});

test("a value is written to memory that has grown since the last write", () => {
  const host = createHost();
  writeI32(host, 16, 1);
  host.memory.grow(1);
  writeI32(host, 65_600, 7);
  assert.equal(host.view.getInt32(65_600, true), 7);
});

test("a string or object is written as a handle, and null as none", () => {
  const host = createHost();
  writeHandle(host, 16, "text");
  assert.equal(host.handles.get(host.view.getInt32(16, true)), "text");
  writeHandle(host, 16, null);
  assert.equal(host.view.getInt32(16, true), 0);
  assert.equal(host.handles.count, 1);
});

for (const [write, none, read] of [
  [writeArray32, 0, view => view.getUint32(16, true)],
  [writeArray64, 0n, view => view.getBigUint64(16, true)],
]) {
  const wide = typeof none === "bigint";
  test(`${write.name} copies the array into a block the managed side frees`, () => {
    const sizes = [];
    const host = createHost((size, memory) => {
      sizes.push(size);
      memory.grow(1);
      return wide ? 65_600n : 65_600;
    });
    write(host, 16, Uint16Array.of(9, 1, 2, 3).subarray(1));
    assert.deepEqual(sizes, [wide ? 6n : 6]);
    assert.equal(Number(read(host.view)), 65_600);
    assert.equal(host.view.getInt32(24, true), 3);
    assert.deepEqual([...new Uint16Array(host.memory.buffer, 65_600, 3)], [1, 2, 3]);
  });

  test(`${write.name} writes null and an empty array without a block`, () => {
    const host = createHost(() => assert.fail("nothing to allocate"));
    write(host, 16, null);
    assert.deepEqual([read(host.view), host.view.getInt32(24, true)], [none, -1]);
    write(host, 16, new Uint8Array());
    assert.deepEqual([read(host.view), host.view.getInt32(24, true)], [none, 0]);
  });

  test(`${write.name} fails when the runtime has no memory left`, () => {
    assert.throws(() => write(createHost(() => none), 16, Uint8Array.of(1)), { name: "NetWasmHostError" });
  });
}

test("a nullable is written as whether it has a value, then the value", () => {
  const host = createHost();
  const read = () => [host.view.getInt32(16, true), host.view.getFloat64(24, true)];
  writeNullable(host, 16, 2, writeF64, value => value + 0.5);
  assert.deepEqual(read(), [1, 2.5]);
  for (const value of [null, undefined]) {
    writeNullable(host, 16, value, assert.fail, assert.fail);
    assert.deepEqual(read(), [0, 2.5]);
  }
});
