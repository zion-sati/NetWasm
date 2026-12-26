// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A JavaScript value to the typed array a number array crosses as: its own kind, or a plain array, whose elements are
// copied into one, as .NET's browser runtime takes them. Undefined crosses as null.

import { NetWasmHostError } from "./managed-errors.mjs";

export const toNumbers = (value, constructor) => toTypedArray(value, constructor, undefined);

// The element of a 64-bit array is a BigInt.
export const toBigIntegers = (value, constructor) => toTypedArray(value, constructor, element => BigInt(element));

function toTypedArray(value, constructor, convert) {
  if (value === null || value === undefined) return null;
  if (value instanceof constructor) return value;
  if (Array.isArray(value)) return constructor.from(value, convert);
  throw new NetWasmHostError(`a number array must be ${constructor.name}, an array, or null`);
}
