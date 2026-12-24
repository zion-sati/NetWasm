// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import {
  lowerBool, lowerI8, lowerU8, lowerChar, lowerI16, lowerU16, lowerI32, lowerU32, lowerI64,
  lowerU64, lowerF32, lowerF64, lowerDate, lowerI52,
} from "./interop-scalar-lowering.mjs";
import { safeNumber } from "./interop-safe-number.mjs";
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

const scalarLowerers = new Map([
  ["bool", lowerBool],
  ["i8", lowerI8],
  ["u8", lowerU8],
  ["char", lowerChar],
  ["i16", lowerI16],
  ["u16", lowerU16],
  ["i32", lowerI32],
  ["u32", lowerU32],
  ["i64", lowerI64],
  ["u64", lowerU64],
  ["f32", lowerF32],
  ["f64", lowerF64],
  ["date", lowerDate],
  ["i52", lowerI52],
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
