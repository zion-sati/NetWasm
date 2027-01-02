// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The pieces of a split app as the caller's own function gives them, for a host that fetches nothing.

import { isLazyPiece } from "./host-files.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { objectKind } from "./object-kind.mjs";

// Takes `loadPiece` out of createHost()'s options.
export function takePieceLoader({ loadPiece, ...appOptions }, files) {
  if (typeof loadPiece !== "function") {
    throw new TypeError(`createHost() needs the option 'loadPiece', for ${files.filter(isLazyPiece).map(file => file.name).join(", ")}`);
  }
  return { appOptions, loadPiece: file => loadGivenPiece(file, loadPiece) };
}

async function loadGivenPiece(file, loadPiece) {
  let module;
  try {
    module = await loadPiece(file);
  } catch (cause) {
    throw new NetWasmHostError(`loadPiece() failed for ${file.name}`, { cause });
  }
  if (objectKind(module) !== "WebAssembly.Module") {
    throw new TypeError(`loadPiece() must return a compiled WebAssembly.Module for ${file.name}`);
  }
  return module;
}
