// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { readTypeSymbols } from "./symbol-sidecar-reader.mjs";

// Diagnostic artifacts with their type-symbols sidecar read, for a host that has the bytes of a deployment's.
export async function readTypeSymbolArtifacts(artifacts) {
  return artifacts?.typeSymbols === undefined ? null : { typeSymbols: readTypeSymbols(artifacts.typeSymbols) };
}
