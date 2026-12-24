// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmExitError } from "./managed-errors.mjs";
import { isWasiExit } from "./wasi-platform.mjs";

// The exit interface, whose module name carries the canonical ABI's prefix in a raw module.
const exitInterface = "wasi:cli/exit@";

// A command's exit completes its run. A session has no run to complete: the program ended, so the session ends, with an
// error that has the exit code. `end` is told before the error unwinds the module, which may have JavaScript frames
// that catch it.
export function endSessionOnExit(providers, end) {
  const ending = { ...providers };
  for (const [module, functions] of Object.entries(providers)) {
    if (!module.includes(exitInterface)) continue;
    ending[module] = Object.freeze(Object.fromEntries(Object.entries(functions).map(([name, exit]) => [name, (...status) => {
      try {
        return exit.apply(functions, status);
      } catch (cause) {
        if (!isWasiExit(cause)) throw cause;
        const error = new NetWasmExitError(cause.code);
        end(error);
        throw error;
      }
    }])));
  }
  return Object.freeze(ending);
}
