// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import * as lowering from "./interop-scalar-lowering.mjs";

// Each function with its value for null, values it takes and what they become, and values it refuses.
const cases = {
  lowerBool: [0, [[true, 1], [false, 0]], [1, "true"]],
  lowerI8: [0, [[-128, -128], [127, 127]], [128, -129, 1.5]],
  lowerU8: [0, [[255, 255]], [256, -1]],
  lowerChar: [0, [["A", 65], ["\uffff", 0xffff]], ["", "AB", 65]],
  lowerI16: [0, [[-32768, -32768]], [32768]],
  lowerU16: [0, [[65535, 65535]], [65536, -1]],
  lowerI32: [0, [[-0x8000_0000, -0x8000_0000]], [0x8000_0000, "1"]],
  lowerU32: [0, [[0xffff_ffff, 0xffff_ffff]], [-1, 0x1_0000_0000]],
  lowerI64: [0n, [[-(2n ** 63n), -(2n ** 63n)]], [2n ** 63n, 1]],
  lowerU64: [0n, [[2n ** 64n - 1n, -1n]], [2n ** 64n, -1n, 1]],
  lowerF32: [0, [[0.1, Math.fround(0.1)]], ["0.1"]],
  lowerF64: [0, [[0.1, 0.1]], [1n]],
  lowerDate: [-62_135_596_800_000, [[new Date(5), 5]], [5]],
  lowerI52: [0n, [[2 ** 53 - 1, 2n ** 53n - 1n]], [2 ** 53, 1.5]],
};

test("every lowering has a case", () => {
  assert.deepEqual(Object.keys(lowering).sort(), Object.keys(cases).sort());
});

for (const [name, [empty, taken, refused]] of Object.entries(cases)) {
  test(`${name} lowers its values and refuses others`, () => {
    const lower = lowering[name];
    assert.equal(lower(null), empty);
    assert.equal(lower(undefined), empty);
    for (const [value, expected] of taken) assert.equal(lower(value), expected);
    for (const value of refused) assert.throws(() => lower(value), { name: "NetWasmHostError" });
  });
}
