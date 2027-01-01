// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { isStackExhaustion } from "./stack-exhaustion.mjs";
import {
  failedExecutionResult,
  normalExecutionResult,
} from "./own-execution-result.mjs";
import { managedExceptionBrand } from "./managed-errors.mjs";
import { isWasiExit } from "./wasi-platform.mjs";
import { reportUnexpectedFailure } from "./unexpected-failure.mjs";

const minSignedInt32 = -0x80000000;
const maxSignedInt32 = 0x7fffffff;

// `run` is the host's call of the program's entry, and `signal` the caller's AbortSignal, which the host has checked.
export async function executeCommand({ run, signal }) {
  if (signal?.aborted) {
    return failedExecutionResult(
      "callerCancellation",
      "execution",
      "caller.cancelled",
      "Command execution was cancelled by the caller before guest entry.");
  }

  let exitCode;
  try {
    exitCode = await run();
  } catch (cause) {
    if (isWasiExit(cause)) return normalExecutionResult(cause.code);
    if (cause?.[managedExceptionBrand] === true) {
      return failedExecutionResult(
        "managedFailure",
        "execution",
        "managed.failure",
        "The managed command failed.");
    }
    // The engine ended the command for running out of call stack, which Wasm code can't catch: most often, recursion
    // deeper than the engine's stack. Its own code says so, and its stack goes to the diagnostics like any other.
    if (isStackExhaustion(cause)) {
      reportUnexpectedFailure("host.stack-exhausted", cause);
      return failedExecutionResult(
        "hostFailure",
        "execution",
        "host.stack-exhausted",
        "The command ran out of the engine's call stack, as recursion too deep for it does.");
    }
    reportUnexpectedFailure("host.command-invoke", cause);
    return failedExecutionResult(
      "hostFailure",
      "execution",
      "host.command-invoke",
      "The execution host could not invoke the canonical command.");
  }
  if (!Number.isInteger(exitCode)
      || exitCode < minSignedInt32
      || exitCode > maxSignedInt32) {
    return failedExecutionResult(
      "contractFailure",
      "execution",
      "contract.command-exit-code",
      "The canonical command did not return a signed 32-bit exit code.");
  }
  return normalExecutionResult(exitCode);
}
