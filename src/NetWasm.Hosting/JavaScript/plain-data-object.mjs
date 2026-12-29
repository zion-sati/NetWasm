// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

export function assertPlainDataObject(value, label) {
  if (!isObjectWithoutSymbols(value)) throw new TypeError(`${label} is invalid`);
  if (!hasOnlyPlainData(value)) throw new TypeError(`${label} must be a plain data object`);
}

export const isPlainDataObject = value => isObjectWithoutSymbols(value) && hasOnlyPlainData(value);

const isObjectWithoutSymbols = value => value !== null && typeof value === "object" && !Array.isArray(value)
  && Object.getOwnPropertySymbols(value).length === 0;

function hasOnlyPlainData(value) {
  const prototype = Object.getPrototypeOf(value);
  return (prototype === null || prototype === Object.prototype)
    && Object.values(Object.getOwnPropertyDescriptors(value))
      .every(descriptor => descriptor.enumerable && "value" in descriptor);
}

export function assertExactDataObject(value, keys, label) {
  assertPlainDataObject(value, label);
  const actualKeys = Object.keys(value).sort();
  if (actualKeys.length !== keys.length
      || actualKeys.some((key, index) => key !== keys[index])) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
