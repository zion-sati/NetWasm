// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { toBigIntegers, toNumbers } from "./host-number-arrays.mjs";

test("a typed array crosses as it is, and null and undefined as null", () => {
  const numbers = Int16Array.of(1), integers = BigInt64Array.of(1n);
  assert.equal(toNumbers(numbers, Int16Array), numbers);
  assert.equal(toBigIntegers(integers, BigInt64Array), integers);
  for (const convert of [toNumbers, toBigIntegers]) {
    assert.equal(convert(null, Uint8Array), null);
    assert.equal(convert(undefined, Uint8Array), null);
  }
});

test("a plain array's elements are converted", () => {
  assert.deepEqual(toNumbers([1, 258], Uint8Array), Uint8Array.of(1, 2));
  assert.deepEqual(toBigIntegers([1, "2", 3n], BigUint64Array), BigUint64Array.of(1n, 2n, 3n));
});

test("any other value is refused", () => {
  for (const value of ["text", Uint8Array.of(1), 1]) {
    assert.throws(() => toNumbers(value, Int32Array),
      { name: "NetWasmHostError", message: "a number array must be Int32Array, an array, or null" });
  }
});
