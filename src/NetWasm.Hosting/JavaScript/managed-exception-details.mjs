// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

const keys = ["message", "stackTrace", "typeId", "typeName"];

// A clone-safe value shared by local export errors and worker transport, from a value this host's own code made.
export function copyManagedExceptionDetails({ typeId, typeName, message, stackTrace }) {
  if (!Number.isInteger(typeId) || typeId <= 0 || typeId > 0x7fffffff || typeName === ""
      || [typeName, message, stackTrace].some(text => text !== null && typeof text !== "string")) {
    throw new TypeError("managed exception details are invalid");
  }
  return Object.freeze({ typeId, typeName, message, stackTrace });
}

// The same from a value another thread sent, which may have any shape: reading it runs none of its accessors.
export function readManagedExceptionDetails(value) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError("managed exception details are invalid");
  }
  const prototype = Object.getPrototypeOf(value);
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actual = Object.keys(descriptors).sort();
  if (prototype !== null && prototype !== Object.prototype
      || actual.length !== keys.length || actual.some((key, index) => key !== keys[index])
      || Object.values(descriptors).some(descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError("managed exception details shape is invalid");
  }
  return copyManagedExceptionDetails(value);
}
