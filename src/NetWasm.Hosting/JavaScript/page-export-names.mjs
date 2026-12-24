// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

const reservedExportNames = new Set([
  "__proto__",
  "close",
  "constructor",
  "failure",
  "prototype",
  "then",
]);

// The names of the exports a generated module lists, sorted.
export function snapshotExportNames(value) {
  if (!Array.isArray(value) || value.some(name => typeof name !== "string"
      || name.length === 0 || reservedExportNames.has(name))) {
    throw new TypeError("page session export names are invalid");
  }
  const names = [...value].sort();
  if (names.some((name, index) => index !== 0 && name === names[index - 1])) {
    throw new TypeError("page session export names must be unique");
  }
  return Object.freeze(names);
}
