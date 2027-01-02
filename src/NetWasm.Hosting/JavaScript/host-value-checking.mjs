// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a JavaScript value may be to cross into managed code as a type the program reads through a handle. Undefined
// crosses as null, as on .NET's browser runtime.

import { NetWasmHostError } from "./managed-errors.mjs";

const isAbsent = value => value === null || value === undefined;
const isObject = value => typeof value === "object" && value !== null || typeof value === "function";

export function checkString(value) {
  if (isAbsent(value)) return null;
  if (typeof value !== "string") throw new NetWasmHostError("string value must be a string or null");
  return value;
}

export function checkObject(value) {
  if (isAbsent(value)) return null;
  if (!isObject(value)) throw new NetWasmHostError("JSObject value must be an object, function, or null");
  return value;
}

// An object or an exception takes any value.
export const checkAny = value => value ?? null;

export const checkArray = value => checkElements(value, "object[]", () => true, "");

export const checkStrings = value =>
  checkElements(value, "string[]", item => isAbsent(item) || typeof item === "string", "strings or null");

export const checkObjects = value =>
  checkElements(value, "JSObject[]", item => isAbsent(item) || isObject(item), "objects, functions, or null");

function checkElements(value, type, takes, elements) {
  if (isAbsent(value)) return null;
  if (!Array.isArray(value)) throw new NetWasmHostError(`${type} value must be an array or null`);
  if (!value.every(takes)) throw new NetWasmHostError(`${type} value must hold ${elements}`);
  return value;
}
