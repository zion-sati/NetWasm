// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import {
  liftInteropScalar,
  liftScalar,
  lowerInteropScalar,
  lowerScalar,
  readScalarValue,
  scalarLifter,
  scalarLowerer,
  writeInteropScalarResult,
} from "./interop-scalar-codec.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const lift = (type, value) => liftInteropScalar({ type, value });
const lower = (type, value) => lowerInteropScalar({ type, value });

test("lifts every JavaScript interop scalar ABI type", () => {
  assert.equal(lift("bool", 0), false);
  assert.equal(lift("bool", -1), true);
  assert.equal(lift("i8", 0xff), -1);
  assert.equal(lift("u8", -1), 255);
  assert.equal(lift("char", 0x1_0041), "A");
  assert.equal(lift("i16", 0xffff), -1);
  assert.equal(lift("u16", -1), 65_535);
  assert.equal(lift("i32", 0xffff_ffff), -1);
  assert.equal(lift("u32", -1), 0xffff_ffff);
  assert.equal(lift("i64", 0xffff_ffff_ffff_ffffn), -1n);
  assert.equal(lift("u64", -1n), 0xffff_ffff_ffff_ffffn);
  assert.equal(lift("f32", 1 / 3), Math.fround(1 / 3));
  assert.equal(lift("f64", Math.PI), Math.PI);
  assert.throws(() => lift("string", 0), /unsupported/);
});

test("lowers every JavaScript interop scalar ABI type", () => {
  assert.deepEqual([
    lower("bool", false), lower("bool", true),
    lower("i8", -128), lower("u8", 255),
    lower("char", "A"), lower("i16", -32_768), lower("u16", 65_535),
    lower("i32", -0x8000_0000), lower("u32", 0xffff_ffff),
    lower("i64", -0x8000_0000_0000_0000n),
    lower("u64", 0xffff_ffff_ffff_ffffn),
    lower("f32", 1 / 3), lower("f64", Math.PI),
  ], [
    0, 1, -128, 255, 65, -32_768, 65_535, -0x8000_0000, 0xffff_ffff,
    -0x8000_0000_0000_0000n, -1n, Math.fround(1 / 3), Math.PI,
  ]);
});

test("rejects values outside the JavaScript interop scalar ABI", () => {
  const invalid = [
    ["bool", 1], ["i8", -129], ["i8", 128], ["u8", -1], ["u8", 256],
    ["char", ""], ["char", "ab"], ["char", 65],
    ["i16", -32_769], ["i16", 32_768], ["u16", -1], ["u16", 65_536],
    ["i32", -0x8000_0001], ["i32", 0x8000_0000],
    ["u32", -1], ["u32", 0x1_0000_0000], ["u32", 0.5],
    ["i64", -0x8000_0000_0000_0001n], ["i64", 0x8000_0000_0000_0000n],
    ["i64", 1], ["u64", -1n], ["u64", 0x1_0000_0000_0000_0000n],
    ["u64", 1], ["f32", "1"], ["f64", 1n], ["string", "value"],
  ];
  for (const [type, value] of invalid) {
    assert.throws(() => lower(type, value), /value|unsupported/);
  }
});

// A DateTime or DateTimeOffset crosses as its Unix milliseconds, a Date here.
test("crosses a date as its Unix milliseconds", () => {
  const lifted = lift("date", 86_400_001);
  assert.ok(lifted instanceof Date);
  assert.equal(lifted.getTime(), 86_400_001);
  assert.equal(lower("date", new Date(-62_135_596_800_000)), -62_135_596_800_000);
  assert.ok(Number.isNaN(lower("date", new Date(Number.NaN))));
  for (const value of [0, "1970-01-01", { getTime: () => 0 }]) {
    assert.throws(() => lower("date", value), /date value must be a Date/);
  }
  const memory = new WebAssembly.Memory({ initial: 1 });
  writeInteropScalarResult({ byteOffset: 8, memory, type: "date", value: lower("date", new Date(1234)) });
  assert.equal(new DataView(memory.buffer).getFloat64(8, true), 1234);
});

// A long marked JSType.Number crosses as a number, exact within 2^53 - 1.
test("crosses an i52 as a safe-integer number", () => {
  assert.equal(lift("i52", 9_007_199_254_740_991n), Number.MAX_SAFE_INTEGER);
  assert.equal(lift("i52", -5n), -5);
  assert.throws(() => lift("i52", 9_007_199_254_740_992n), /outside/);
  assert.equal(lower("i52", -9_007_199_254_740_991), -9_007_199_254_740_991n);
  for (const value of [0.5, 2 ** 53, "1", 1n]) assert.throws(() => lower("i52", value), /i52 value/);
  const memory = new WebAssembly.Memory({ initial: 1 });
  writeInteropScalarResult({ byteOffset: 0, memory, type: "i52", value: lower("i52", 42) });
  assert.equal(readScalarValue(memory, 0, "i52"), 42);
});

// As on .NET's browser runtime, null where C# expects a plain value is its default.
test("lowers null or undefined to the scalar's default", () => {
  for (const missing of [null, undefined]) {
    assert.deepEqual(
      ["bool", "i8", "u8", "char", "i16", "u16", "i32", "u32", "i64", "u64", "f32", "f64", "date"]
        .map(type => lower(type, missing)),
      [0, 0, 0, 0, 0, 0, 0, 0, 0n, 0n, 0, 0, -62_135_596_800_000]);
    assert.equal(lower("i52", missing), 0n);
  }
});

// A nullable's record holds its value at the scalar's own width.
test("reads every scalar at its own width", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const view = new DataView(memory.buffer);
  view.setInt32(0, 0x1_0141, true);
  view.setFloat64(8, 1234, true);
  view.setBigInt64(16, -2n, true);
  assert.deepEqual(
    [readScalarValue(memory, 0, "bool"), readScalarValue(memory, 0, "i8"), readScalarValue(memory, 0, "u8"),
      readScalarValue(memory, 0, "char"), readScalarValue(memory, 0, "i16"), readScalarValue(memory, 0, "i32"),
      readScalarValue(memory, 8, "f64"), readScalarValue(memory, 16, "i64"), readScalarValue(memory, 16, "u64")],
    [true, 65, 65, "\u0141", 0x141, 0x1_0141, 1234, -2n, 0xffff_ffff_ffff_fffen]);
  assert.equal(readScalarValue(memory, 8, "date").getTime(), 1234);
  view.setFloat32(24, 0.5, true);
  assert.deepEqual(
    [readScalarValue(memory, 0, "u16"), readScalarValue(memory, 16, "u32"), readScalarValue(memory, 24, "f32")],
    [0x141, 0xffff_fffe, 0.5]);
  assert.throws(() => readScalarValue(memory, 0, "string"), /unsupported/);
});

test("writes every scalar result using the frozen little-endian status ABI", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const values = [
    ["bool", 0, 1], ["i8", 4, -1], ["u8", 8, 255], ["char", 12, 65],
    ["i16", 16, -2], ["u16", 20, 65_534], ["i32", 24, -3],
    ["u32", 28, 0xffff_fffd], ["i64", 32, -4n],
    ["u64", 40, -5n], ["f32", 48, Math.fround(1 / 3)], ["f64", 56, Math.PI],
  ];
  for (const [type, byteOffset, value] of values) {
    writeInteropScalarResult({ byteOffset, memory, type, value });
  }
  const view = new DataView(memory.buffer);
  assert.deepEqual([
    view.getInt32(0, true), view.getInt32(4, true), view.getUint32(8, true),
    view.getUint32(12, true), view.getInt32(16, true), view.getUint32(20, true),
    view.getInt32(24, true), view.getUint32(28, true), view.getBigInt64(32, true),
    view.getBigUint64(40, true), view.getFloat32(48, true), view.getFloat64(56, true),
  ], [1, -1, 255, 65, -2, 65_534, -3, 0xffff_fffd, -4n,
    0xffff_ffff_ffff_fffbn, Math.fround(1 / 3), Math.PI]);
  assert.throws(() => writeInteropScalarResult({
    byteOffset: 0, memory, type: "string", value: 0,
  }), /unsupported/);
  assert.throws(() => writeInteropScalarResult({
    byteOffset: 0, memory: {}, type: "i32", value: 0,
  }), /memory/);
});

test("rejects malformed scalar requests", () => {
  for (const action of [liftInteropScalar, lowerInteropScalar]) {
    for (const value of [
      null, [], {}, { type: "u8" }, { type: "u8", value: 1, extra: true },
      { type: "u8", value: 1, [Symbol("invalid")]: true },
      Object.defineProperty({ type: "u8" }, "value", { enumerable: true, get: () => 1 }),
    ]) assert.throws(() => action(value), TypeError);
  }
  const valid = {
    byteOffset: 0, memory: new WebAssembly.Memory({ initial: 1 }), type: "u8", value: 1,
  };
  for (const value of [null, [], {}, { ...valid, extra: true }, {
    ...valid, [Symbol("invalid")]: true,
  }, Object.defineProperty({ ...valid }, "value", { enumerable: true, get: () => 1 })]) {
    assert.throws(() => writeInteropScalarResult(value), TypeError);
  }
});

// What a function gives for a value: its result, or the type and message of what it throws.
function outcome(action) {
  try {
    const value = action();
    // An invalid Date equals no other, so a Date is compared by its time.
    return value instanceof Date ? { date: value.getTime() } : { value };
  } catch (error) {
    return { error: error.constructor.name, message: error.message };
  }
}

// The lifting and lowering a call site chooses once for its type are the ones liftScalar and lowerScalar apply.
test("chooses the same lifting and lowering for a scalar type as each value would take", () => {
  const types = ["bool", "i8", "u8", "char", "i16", "u16", "i32", "u32", "i64", "u64", "f32", "f64", "date", "i52"];
  const samples = [
    null, undefined, true, false, 0, 1, -1, 0.5, 127, 128, -129, 255, 256, 65_535, 65_536, 2 ** 31, -(2 ** 31) - 1,
    2 ** 32, 2 ** 53, Number.NaN, "A", "AB", "", 0n, -1n, 2n ** 63n, 2n ** 64n, new Date(5), {},
  ];
  for (const type of types) {
    const lower = scalarLowerer(type);
    const lift = scalarLifter(type);
    for (const sample of samples) {
      assert.deepEqual(outcome(() => lower(sample)), outcome(() => lowerScalar(type, sample)), `${type} lower`);
      assert.deepEqual(outcome(() => lower(sample)), outcome(() => lowerInteropScalar({ type, value: sample })));
      if (typeof sample === "number" || typeof sample === "bigint") {
        assert.deepEqual(outcome(() => lift(sample)), outcome(() => liftScalar(type, sample)), `${type} lift`);
      }
    }
  }
  assert.equal(scalarLowerer("u32")(0xffff_ffff), 0xffff_ffff);
  assert.equal(scalarLowerer("date")(null), -62_135_596_800_000);
  assert.equal(scalarLowerer("i52")(undefined), 0n);
});

// Types are looked up only among the scalars: a name an object's prototype has is no type, and fails when a value
// crosses, not when its function is chosen.
test("fails an unknown scalar type when a value crosses, whatever its name", () => {
  for (const type of ["constructor", "__proto__", "toString", "hasOwnProperty", "valueOf", "void", "string",
    "i32?", undefined, null, 1]) {
    const lower = scalarLowerer(type);
    const lift = scalarLifter(type);
    for (const value of [null, undefined, 1, 1n]) {
      for (const action of [() => lower(value), () => lift(value), () => lowerScalar(type, value),
        () => liftScalar(type, value)]) {
        assert.throws(action, error => error instanceof NetWasmHostError
          && error.message === `unsupported scalar type ${type}`, String(type));
      }
    }
  }
  // A symbol has no name to report; it fails as it always did, naming no type.
  const symbol = Symbol("type");
  assert.throws(() => scalarLowerer(symbol)(1), TypeError);
  assert.throws(() => lowerScalar(symbol, null), TypeError);
});
