// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError } from "./managed-errors.mjs";

const valueKeys = ["type", "value"];
const writeKeys = ["byteOffset", "memory", "type", "value"];

// The request forms check an object a caller built. The runtime's own calls,
// one per JSImport or JSExport call, pass the values directly: checking an
// object the runtime has just built made most of a call's cost.
export function liftInteropScalar(request) {
  assertExactDataObject(request, valueKeys, "interop scalar lift");
  return liftScalar(request.type, request.value);
}

export function lowerInteropScalar(request) {
  assertExactDataObject(request, valueKeys, "interop scalar lower");
  return lowerScalar(request.type, request.value);
}

export function writeInteropScalarResult(request) {
  assertExactDataObject(request, writeKeys, "interop scalar result write");
  writeScalarResult(request.memory, request.byteOffset, request.type, request.value);
}

// Each scalar type's lifting and lowering, chosen once: a call site that knows its type takes the function for it
// rather than finding the type on every value. A Map, so that no type name reaches an object's prototype.
const scalarLifters = new Map([
  ["bool", value => value !== 0],
  ["i8", value => (value << 24) >> 24],
  ["u8", value => value & 0xff],
  ["char", value => String.fromCharCode(value & 0xffff)],
  ["i16", value => (value << 16) >> 16],
  ["u16", value => value & 0xffff],
  ["i32", value => value | 0],
  ["u32", value => value >>> 0],
  ["i64", value => BigInt.asIntN(64, value)],
  ["u64", value => BigInt.asUintN(64, value)],
  ["f32", value => Math.fround(value)],
  ["f64", value => value],
  ["date", value => new Date(value)],
  ["i52", value => safeNumber(value)],
]);

export function liftScalar(type, value) {
  const lift = scalarLifters.get(type);
  if (lift === undefined) throw new NetWasmHostError(`unsupported scalar type ${type}`);
  return lift(value);
}

/** The function that lifts a scalar of this type; for any other type, one that fails as liftScalar does. */
export function scalarLifter(type) {
  return scalarLifters.get(type) ?? (value => liftScalar(type, value));
}

// A long crossing as a Number must be one JavaScript represents exactly.
function safeNumber(value) {
  const number = Number(value);
  if (!Number.isSafeInteger(number)) throw new NetWasmHostError("i52 value is outside 2^53 - 1");
  return number;
}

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

const u32Lowering = integerLowering("u32", 0, 0xffff_ffff);

const scalarLowerers = new Map([
  ["bool", lowering(0, value => {
    if (typeof value !== "boolean") throw new NetWasmHostError("bool value must be a boolean");
    return value ? 1 : 0;
  })],
  ["i8", integerLowering("i8", -0x80, 0x7f)],
  ["u8", integerLowering("u8", 0, 0xff)],
  ["char", lowering(0, value => {
    if (typeof value !== "string" || value.length !== 1) {
      throw new NetWasmHostError("char value must be one UTF-16 code unit");
    }
    return value.charCodeAt(0);
  })],
  ["i16", integerLowering("i16", -0x8000, 0x7fff)],
  ["u16", integerLowering("u16", 0, 0xffff)],
  ["i32", integerLowering("i32", -0x8000_0000, 0x7fff_ffff)],
  ["u32", value => u32Lowering(value) >>> 0],
  ["i64", lowering(0n, value => {
    if (typeof value !== "bigint" || value < -0x8000_0000_0000_0000n
        || value > 0x7fff_ffff_ffff_ffffn) {
      throw new NetWasmHostError("i64 value is outside its range");
    }
    return BigInt.asIntN(64, value);
  })],
  ["u64", lowering(0n, value => {
    if (typeof value !== "bigint" || value < 0n || value > 0xffff_ffff_ffff_ffffn) {
      throw new NetWasmHostError("u64 value is outside its range");
    }
    return BigInt.asIntN(64, value);
  })],
  ["f32", lowering(0, value => {
    if (typeof value !== "number") throw new NetWasmHostError("f32 value must be a number");
    return Math.fround(value);
  })],
  ["f64", lowering(0, value => {
    if (typeof value !== "number") throw new NetWasmHostError("f64 value must be a number");
    return value;
  })],
  ["date", lowering(-62_135_596_800_000, value => {
    if (!(value instanceof Date)) throw new NetWasmHostError("date value must be a Date");
    return value.getTime();
  })],
  ["i52", lowering(0n, value => {
    if (!Number.isSafeInteger(value)) throw new NetWasmHostError("i52 value must be an integer within 2^53 - 1");
    return BigInt(value);
  })],
]);

export function lowerScalar(type, value) {
  const lower = scalarLowerers.get(type);
  if (lower === undefined) throw new NetWasmHostError(`unsupported scalar type ${type}`);
  return lower(value);
}

/** The function that lowers a scalar of this type; for any other type, one that fails as lowerScalar does. */
export function scalarLowerer(type) {
  return scalarLowerers.get(type) ?? (value => lowerScalar(type, value));
}

export function writeScalarResult(memory, byteOffset, type, value) {
  if (!(memory instanceof WebAssembly.Memory)) {
    throw new NetWasmHostError("interop scalar result memory is unavailable");
  }
  const view = memoryView(memory);
  switch (type) {
    case "bool": case "i8": case "i16": case "i32":
      view.setInt32(byteOffset, value, true); break;
    case "u8": case "char": case "u16": case "u32":
      view.setUint32(byteOffset, value, true); break;
    case "i64": case "i52": view.setBigInt64(byteOffset, value, true); break;
    case "u64": view.setBigUint64(byteOffset, BigInt.asUintN(64, value), true); break;
    case "f32": view.setFloat32(byteOffset, value, true); break;
    case "f64": case "date": view.setFloat64(byteOffset, value, true); break;
    default: throw new NetWasmHostError(`unsupported scalar result type ${type}`);
  }
}

// Reads a scalar written at its own width, as a nullable's record holds it.
export function readScalarValue(memory, byteOffset, type) {
  const view = memoryView(memory);
  switch (type) {
    case "bool": return view.getUint8(byteOffset) !== 0;
    case "i8": return view.getInt8(byteOffset);
    case "u8": return view.getUint8(byteOffset);
    case "char": return String.fromCharCode(view.getUint16(byteOffset, true));
    case "i16": return view.getInt16(byteOffset, true);
    case "u16": return view.getUint16(byteOffset, true);
    case "i32": return view.getInt32(byteOffset, true);
    case "u32": return view.getUint32(byteOffset, true);
    case "i64": return view.getBigInt64(byteOffset, true);
    case "u64": return view.getBigUint64(byteOffset, true);
    case "f32": return view.getFloat32(byteOffset, true);
    case "f64": return view.getFloat64(byteOffset, true);
    case "date": return new Date(view.getFloat64(byteOffset, true));
    case "i52": return safeNumber(view.getBigInt64(byteOffset, true));
    default: throw new NetWasmHostError(`unsupported scalar value type ${type}`);
  }
}

// A view stays valid until memory grows and replaces its buffer.
let viewedBuffer;
let view;

function memoryView(memory) {
  if (memory.buffer !== viewedBuffer) {
    viewedBuffer = memory.buffer;
    view = new DataView(viewedBuffer);
  }
  return view;
}

function assertExactDataObject(value, keys, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actualKeys = Object.keys(descriptors).sort();
  if (actualKeys.length !== keys.length
      || actualKeys.some((key, index) => key !== keys[index])
      || Object.values(descriptors).some(
        descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
