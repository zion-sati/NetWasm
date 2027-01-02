// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The end of a program that an unhandled exception stops in the middle of its own code, as one that leaves a finalizer
// does. The code that waited for it never goes on, so the session ends as well as the call.

import { NetWasmManagedError } from "./managed-errors.mjs";

// The program calls it after it reported the exception. `halt` hears of it before the error unwinds the program, which
// may have JavaScript frames that catch it.
export const endProgram = (reporter, halt) => () => {
  const { typeId, message } = reporter.consumeTerminalEvent();
  const error = new NetWasmManagedError(undefined, { managedType: typeId });
  error.message = message ?? `managed type#${typeId}`;
  halt(error);
  throw error;
};
