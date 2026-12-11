// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import {
  projectManagedInteropMemoryOffset,
  readManagedInteropString,
  readMemoryView,
  readString,
  readValueArray,
  writeManagedInteropString,
  writeString,
} from "./managed-interop-memory-codec.mjs";

const layouts = Object.freeze({
  wasm32: Object.freeze({
    stringLengthOffset: 4, stringDataOffset: 8,
    arrayLengthOffset: 4, arrayDataPointerOffset: 8,
    spanReferenceOffset: 0, spanLengthOffset: 4,
  }),
  wasm64: Object.freeze({
    stringLengthOffset: 8, stringDataOffset: 12,
    arrayLengthOffset: 8, arrayDataPointerOffset: 16,
    spanReferenceOffset: 0, spanLengthOffset: 8,
  }),
});

test("reads and writes managed UTF-16 strings at both target widths", () => {
  for (const target of ["wasm32", "wasm64"]) {
    const memory = new WebAssembly.Memory({ initial: 1 });
    const reference = target === "wasm32" ? 16 : 16n;
    const layout = layouts[target];
    const value = `${"x".repeat(8192)}Z`;
    new DataView(memory.buffer).setInt32(
      16 + layout.stringLengthOffset, value.length, true);
    writeManagedInteropString({ memory, reference, target, targetLayout: layout, value });
    assert.equal(readManagedInteropString({ memory, reference, target, targetLayout: layout }), value);
    const nullReference = target === "wasm32" ? 0 : 0n;
    assert.equal(readManagedInteropString({
      memory: null, reference: nullReference, target, targetLayout: layout,
    }), null);
  }
});

// The runtime's direct forms copy code units in bulk at an even address and one at a time at an odd one; both
// keep lone surrogates, which a managed string may hold, and write little-endian code units.
test("copies strings with lone surrogates at even and odd addresses through the direct forms", () => {
  const layout = layouts.wasm32;
  const value = `a\uD800b\uDFFFc${"\u00E9".repeat(9000)}\uD83D\uDE00`;
  for (const reference of [16, 17]) {
    const memory = new WebAssembly.Memory({ initial: 1 });
    const view = new DataView(memory.buffer);
    view.setInt32(reference + layout.stringLengthOffset, value.length, true);
    writeString(value, reference, "wasm32", layout, memory);
    assert.equal(view.getUint16(reference + layout.stringDataOffset + 2, true), 0xD800);
    assert.equal(view.getUint16(reference + layout.stringDataOffset + 6, true), 0xDFFF);
    assert.equal(readString(reference, "wasm32", layout, memory), value);
  }
});

test("copies strings in the current buffer after memory grows and across memories", () => {
  const layout = layouts.wasm32;
  const first = new WebAssembly.Memory({ initial: 1 });
  const second = new WebAssembly.Memory({ initial: 1 });
  const place = (memory, reference, value) => {
    new DataView(memory.buffer).setInt32(reference + layout.stringLengthOffset, value.length, true);
    writeString(value, reference, "wasm32", layout, memory);
  };
  place(first, 16, "before");
  assert.equal(readString(16, "wasm32", layout, first), "before");
  first.grow(1);
  // Past the first page, so only the grown buffer holds it.
  place(first, 65_600, "after growth");
  assert.equal(readString(65_600, "wasm32", layout, first), "after growth");
  assert.equal(readString(16, "wasm32", layout, first), "before");
  place(second, 16, "other");
  assert.equal(readString(16, "wasm32", layout, second), "other");
  assert.equal(readString(16, "wasm32", layout, first), "before");
});

// A managed array going out to JavaScript is copied, so the guest's array and the typed array stay independent.
// (A number array coming into managed code is staged; see value-array-staging.test.mjs.)
test("copies every managed number array out as its typed array at both widths", () => {
  const cases = [
    [Uint8Array, [1, 255]], [Int8Array, [-1, 2]], [Int16Array, [-300, 4]], [Uint16Array, [65_535, 1]],
    [Int32Array, [-70_000, 9]], [Uint32Array, [4_000_000_000, 3]],
    [BigInt64Array, [-(2n ** 40n), 5n]], [BigUint64Array, [2n ** 63n, 1n]],
    [Float32Array, [1.5, -2.25]], [Float64Array, [Math.PI, -0.5]],
  ];
  for (const target of ["wasm32", "wasm64"]) {
    for (const [constructor, values] of cases) {
      const memory = new WebAssembly.Memory({ initial: 1 });
      const reference = target === "wasm32" ? 16 : 16n;
      const layout = layouts[target];
      const view = new DataView(memory.buffer);
      view.setInt32(16 + layout.arrayLengthOffset, values.length, true);
      // An odd data address proves the copy does not depend on element alignment.
      if (target === "wasm32") view.setUint32(16 + layout.arrayDataPointerOffset, 129, true);
      else view.setBigUint64(16 + layout.arrayDataPointerOffset, 129n, true);
      const elements = new constructor(values);
      new Uint8Array(memory.buffer, 129, elements.byteLength).set(new Uint8Array(elements.buffer));
      const result = readValueArray(reference, target, layout, memory, constructor);
      assert.ok(result instanceof constructor);
      assert.deepEqual([...result], values, `${target} ${constructor.name}`);
      result[0] = values[1];
      assert.deepEqual([...readValueArray(reference, target, layout, memory, constructor)], values);
      assert.equal(readValueArray(target === "wasm32" ? 0 : 0n, target, layout, null, constructor), null);
    }
  }
});

// Writes a span at `spanAddress` whose elements start at `dataAddress`.
function writeSpan(memory, target, spanAddress, dataAddress, length) {
  const layout = layouts[target];
  const view = new DataView(memory.buffer);
  if (target === "wasm32") view.setUint32(spanAddress + layout.spanReferenceOffset, dataAddress, true);
  else view.setBigUint64(spanAddress + layout.spanReferenceOffset, BigInt(dataAddress), true);
  view.setInt32(spanAddress + layout.spanLengthOffset, length, true);
  return target === "wasm32" ? spanAddress : BigInt(spanAddress);
}

test("views every span element type over linear memory at both widths", () => {
  const cases = [
    [Uint8Array, [255, 1]], [Int8Array, [-1, 2]], [Int16Array, [-300, 4]],
    [Uint16Array, [65_535, 1]], [Int32Array, [-70_000, 9]], [Uint32Array, [4_000_000_000, 3]],
    [BigInt64Array, [-(2n ** 40n), 5n]], [BigUint64Array, [2n ** 63n, 1n]],
    [Float32Array, [1.5, -2.25]], [Float64Array, [Math.PI, -0.5]],
  ];
  for (const target of ["wasm32", "wasm64"]) {
    for (const [constructor, values] of cases) {
      const memory = new WebAssembly.Memory({ initial: 1 });
      const reference = writeSpan(memory, target, 16, 128, values.length);
      new constructor(memory.buffer, 128, values.length).set(values);
      const result = readMemoryView(reference, target, layouts[target], memory, constructor);
      assert.ok(result instanceof constructor);
      assert.equal(result.buffer, memory.buffer, "a view, not a copy");
      assert.equal(result.byteOffset, 128);
      assert.deepEqual([...result], values, `${target} ${constructor.name}`);
      result[0] = values[1];
      assert.equal(new constructor(memory.buffer, 128, 1)[0], values[1], "writes reach the guest");
    }
  }
});

test("views an empty span at any address", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  for (const dataAddress of [0, 129]) {
    const result = readMemoryView(
      writeSpan(memory, "wasm32", 16, dataAddress, 0), "wasm32", layouts.wasm32, memory, Int32Array);
    assert.equal(result.length, 0);
    assert.equal(result.buffer, memory.buffer);
  }
});

test("rejects invalid span types, ranges and alignment", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const read = (reference, constructor = Int32Array, target = "wasm32") =>
    readMemoryView(reference, target, layouts[target], memory, constructor);
  assert.throws(() => read(writeSpan(memory, "wasm32", 16, 128, 1), Array), /memory-view type/);
  assert.throws(() => read(writeSpan(memory, "wasm32", 16, 128, -1)), /outside linear memory/);
  assert.throws(() => read(writeSpan(memory, "wasm32", 16, 65_532, 2)), /outside linear memory/);
  assert.throws(() => read(writeSpan(memory, "wasm64", 16, 2 ** 53, 1), Int32Array, "wasm64"),
    /outside linear memory/);
  assert.throws(() => read(writeSpan(memory, "wasm32", 16, 130, 1)), /not aligned/);
  assert.deepEqual([...read(writeSpan(memory, "wasm32", 16, 131, 1), Uint8Array)], [0]);
});

test("rejects invalid value-array types and ranges", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const layout = layouts.wasm32;
  const view = new DataView(memory.buffer);
  view.setInt32(20, 2, true);
  view.setUint32(24, 128, true);
  assert.throws(() => readValueArray(16, "wasm32", layout, memory, Array), /value-array type/);
  view.setInt32(20, 16_384, true);
  assert.throws(() => readValueArray(16, "wasm32", layout, memory, Float64Array), /outside linear memory/);
  view.setInt32(20, -1, true);
  assert.throws(() => readValueArray(16, "wasm32", layout, memory, Uint8Array), /outside/);
  view.setInt32(20, 3, true);
  view.setUint32(24, 65_535, true);
  assert.throws(() => readValueArray(16, "wasm32", layout, memory, Uint8Array), /outside/);
});

test("rejects invalid values and memory ranges without partial writes", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const layout = layouts.wasm32;
  const view = new DataView(memory.buffer);
  view.setInt32(20, 2, true);
  assert.throws(() => writeManagedInteropString({
    memory, reference: 16, target: "wasm32", targetLayout: layout, value: "x",
  }), /destination/);
  assert.throws(() => writeManagedInteropString({
    memory, reference: 16, target: "wasm32", targetLayout: layout, value: null,
  }), TypeError);
  view.setInt32(20, -1, true);
  assert.throws(() => readManagedInteropString({
    memory, reference: 16, target: "wasm32", targetLayout: layout,
  }), /outside/);

  assert.throws(() => readManagedInteropString({
    memory: {}, reference: 16, target: "wasm32", targetLayout: layout,
  }), /memory/);
  assert.throws(() => readManagedInteropString({
    memory, reference: 16, target: "component", targetLayout: layout,
  }), /target/);
  assert.throws(() => readManagedInteropString({
    memory, reference: Number.MAX_SAFE_INTEGER, target: "wasm32", targetLayout: layout,
  }), /descriptor/);
  assert.throws(() => readManagedInteropString({
    memory, reference: 65_535, target: "wasm32", targetLayout: layout,
  }), /outside/);
  assert.equal(projectManagedInteropMemoryOffset({
    address: 32n, memory, target: "wasm64",
  }), 32);
});

// The direct forms take the runtime's values without a request object to check, so they must reject the same bad
// values and ranges themselves, and write nothing when they do.
test("the direct string forms reject bad values and ranges without partial writes", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const layout = layouts.wasm32;
  const view = new DataView(memory.buffer);
  const untouched = () => new Uint8Array(memory.buffer, 24, 16).every(byte => byte === 0xAA);
  new Uint8Array(memory.buffer, 24, 16).fill(0xAA);
  view.setInt32(20, 2, true);
  assert.throws(() => writeString("x", 16, "wasm32", layout, memory), /destination/);
  assert.throws(() => writeString("xyz", 16, "wasm32", layout, memory), /destination/);
  assert.throws(() => writeString(null, 16, "wasm32", layout, memory), TypeError);
  assert.throws(() => writeString(42, 16, "wasm32", layout, memory), TypeError);
  assert.throws(() => writeString("xy", 16, "component", layout, memory), /target/);
  assert.throws(() => writeString("xy", 16, "wasm32", layout, {}), /memory/);
  assert.ok(untouched());
  view.setInt32(65_520 + layout.stringLengthOffset, 8, true);
  assert.throws(() => writeString("12345678", 65_520, "wasm32", layout, memory), /destination/);
  view.setInt32(20, -1, true);
  assert.throws(() => readString(16, "wasm32", layout, memory), /outside/);
  view.setInt32(20, 0x7fffffff, true);
  assert.throws(() => readString(16, "wasm32", layout, memory), /outside/);
  assert.equal(readString(0, "wasm32", layout, memory), null);
  assert.equal(readString(0n, "wasm64", layouts.wasm64, memory), null);
});

// A bulk write covers exactly the string's code units: the bytes on either side stay as they were.
test("a string write touches only its own code units at both widths", () => {
  for (const target of ["wasm32", "wasm64"]) {
    const memory = new WebAssembly.Memory({ initial: 1 });
    const layout = layouts[target];
    const reference = target === "wasm32" ? 16 : 16n;
    const data = 16 + layout.stringDataOffset;
    const value = "\u00E9t\u00E9";
    new Uint8Array(memory.buffer).fill(0xAA, data, data + 64);
    new DataView(memory.buffer).setInt32(16 + layout.stringLengthOffset, value.length, true);
    writeString(value, reference, target, layout, memory);
    const bytes = new Uint8Array(memory.buffer);
    assert.deepEqual([...bytes.subarray(data, data + 6)], [0xE9, 0, 0x74, 0, 0xE9, 0]);
    assert.ok(bytes.subarray(data + 6, data + 64).every(byte => byte === 0xAA));
    assert.equal(readString(reference, target, layout, memory), value);
  }
});

test("rejects malformed managed-memory requests", () => {
  const read = {
    memory: new WebAssembly.Memory({ initial: 1 }),
    reference: 0,
    target: "wasm32",
    targetLayout: layouts.wasm32,
  };
  for (const action of [readManagedInteropString]) {
    for (const value of [
      null, [], {}, { ...read, extra: true }, { ...read, [Symbol("invalid")]: true },
      Object.defineProperty({ ...read }, "reference", { enumerable: true, get: () => 0 }),
    ]) assert.throws(() => action(value), TypeError);
  }
  const write = { ...read, value: "" };
  for (const action of [writeManagedInteropString]) {
    for (const value of [
      null, [], {}, { ...write, extra: true }, { ...write, [Symbol("invalid")]: true },
      Object.defineProperty({ ...write }, "value", { enumerable: true, get: () => "" }),
    ]) assert.throws(() => action(value), TypeError);
  }
  for (const value of [
    null, [], {}, { address: 0, memory: read.memory, target: "wasm32", extra: true },
  ]) assert.throws(() => projectManagedInteropMemoryOffset(value), TypeError);
});
