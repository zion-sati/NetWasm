// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Gives the reports of exceptions the type names of the build's file, read when the first one asks. `names` are the file's
// bytes, or undefined without one. A host whose program takes edits has read them already.
export function createTypeNameLoader(names, readTypeNames = () => undefined) {
  return async () => ({ typeSymbols: names === undefined || names.types !== undefined ? names : readTypeNames(names) });
}
