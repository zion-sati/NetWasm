// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";
import { isStackExhaustion } from "./stack-exhaustion.mjs";

// Whether what a call into the module threw is the engine's own: a trap, or a call stack that ran out. Neither runs
// the module's finally blocks, so the module may have stopped halfway through any change to its state. An overflow
// that hit just before the module was entered counts too: the engine's error doesn't tell the two apart.
export function isEngineCrash(error) {
  if (error instanceof NetWasmHostError || error instanceof NetWasmManagedError) return false;
  return error instanceof WebAssembly.RuntimeError || isStackExhaustion(error);
}
