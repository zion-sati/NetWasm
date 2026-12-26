// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A JavaScript value to the Wasm value of its scalar type, one function a type, so that a generated host carries only
// those its program uses.

import { NetWasmHostError } from "./managed-errors.mjs";

// The value a plain scalar takes for null or undefined, as .NET's browser runtime
// gives it: the default, and DateTime.MinValue for a date.
function lowering(defaultValue, lower) {
  return value => value === null || value === undefined ? defaultValue : lower(value);
}

function integerLowering(type, minimum, maximum) {
  return lowering(0, value => {
    if (!Number.isInteger(value) || value < minimum || value > maximum) {
      throw new NetWasmHostError(`${type} value is outside its range`);
    }
    return value;
  });
}

export const lowerBool = /* @__PURE__ */ lowering(0, value => {
  if (typeof value !== "boolean") throw new NetWasmHostError("bool value must be a boolean");
  return value ? 1 : 0;
});

export const lowerI8 = /* @__PURE__ */ integerLowering("i8", -0x80, 0x7f);

export const lowerU8 = /* @__PURE__ */ integerLowering("u8", 0, 0xff);

export const lowerChar = /* @__PURE__ */ lowering(0, value => {
  if (typeof value !== "string" || value.length !== 1) {
    throw new NetWasmHostError("char value must be one UTF-16 code unit");
  }
  return value.charCodeAt(0);
});

export const lowerI16 = /* @__PURE__ */ integerLowering("i16", -0x8000, 0x7fff);

export const lowerU16 = /* @__PURE__ */ integerLowering("u16", 0, 0xffff);

export const lowerI32 = /* @__PURE__ */ integerLowering("i32", -0x8000_0000, 0x7fff_ffff);

const u32Lowering = /* @__PURE__ */ integerLowering("u32", 0, 0xffff_ffff);

export const lowerU32 = value => u32Lowering(value) >>> 0;

export const lowerI64 = /* @__PURE__ */ lowering(0n, value => {
  if (typeof value !== "bigint" || value < -0x8000_0000_0000_0000n
      || value > 0x7fff_ffff_ffff_ffffn) {
    throw new NetWasmHostError("i64 value is outside its range");
  }
  return BigInt.asIntN(64, value);
});

export const lowerU64 = /* @__PURE__ */ lowering(0n, value => {
  if (typeof value !== "bigint" || value < 0n || value > 0xffff_ffff_ffff_ffffn) {
    throw new NetWasmHostError("u64 value is outside its range");
  }
  return BigInt.asIntN(64, value);
});

export const lowerF32 = /* @__PURE__ */ lowering(0, value => {
  if (typeof value !== "number") throw new NetWasmHostError("f32 value must be a number");
  return Math.fround(value);
});

export const lowerF64 = /* @__PURE__ */ lowering(0, value => {
  if (typeof value !== "number") throw new NetWasmHostError("f64 value must be a number");
  return value;
});

export const lowerDate = /* @__PURE__ */ lowering(-62_135_596_800_000, value => {
  if (!(value instanceof Date)) throw new NetWasmHostError("date value must be a Date");
  return value.getTime();
});

export const lowerI52 = /* @__PURE__ */ lowering(0n, value => {
  if (!Number.isSafeInteger(value)) throw new NetWasmHostError("i52 value must be an integer within 2^53 - 1");
  return BigInt(value);
});
