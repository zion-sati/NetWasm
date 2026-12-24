// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:cli/exit for a generated host. The program ended, so its session ends, with an error that has the exit code.
// `halt` hears of it before the error unwinds the program, which may have JavaScript frames that catch it.

import { NetWasmExitError } from "./managed-errors.mjs";

// Serves exit too, whose result<_, _> is the code: 0 is ok and 1 is err.
export const exitWithCode = halt => code => {
  const error = new NetWasmExitError(code);
  halt(error);
  throw error;
};
