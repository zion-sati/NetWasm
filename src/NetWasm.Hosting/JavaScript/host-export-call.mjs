// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What every generated export call shares: how a call starts, and which error a failed one gives its caller. `host` is
// the running instance. A generated line has no rule of its own about failures.

import { isEngineCrash } from "./engine-crash.mjs";
import { NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";

// Starts a call: the session must be open, and a JavaScript import may call back into an export while managed frames
// are live, up to a depth. Returns the action that ends the call.
export function enterExport(host, name, given, count) {
  host.assertAvailable();
  if (given > count) throw new NetWasmHostError(`managed export ${name} received an invalid argument count`);
  return host.enterExport();
}

// Throws the error a failed call gives its caller, or returns the managed failure an asynchronous export rejects with.
export function exportFailure(host, name, thrown) {
  const cause = managedFailure(host, name, thrown);
  if (cause instanceof NetWasmHostError || cause instanceof NetWasmManagedError) throw offeredOr(host, cause);
  // An unhandled managed exception traps too, after it reported itself. That is no crash: the session stays usable.
  if (cause instanceof WebAssembly.RuntimeError) {
    const event = host.reporter.consumeTerminalEvent();
    if (event !== undefined) {
      host.exports.exception_clear_active();
      throw offeredOr(host, new NetWasmManagedError(name, { cause, managedType: event.typeId }));
    }
  }
  if (isEngineCrash(cause)) {
    host.fail(cause);
    throw cause;
  }
  return offeredOr(host, new NetWasmManagedError(name, { cause }));
}

// A JSException that holds a JavaScript error leaves the export's catch having offered that error, which the caller gets
// in place of the managed failure, as .NET's browser runtime gives the error back.
export function offeredOr(host, failure) {
  // A program without imports has no JavaScript errors.
  const offered = host.errors?.takeExportFailure() ?? null;
  return offered === null ? failure : offered.value;
}

// The managed exception a call left with, or what the call itself threw.
function managedFailure(host, name, cause) {
  if (!(cause instanceof WebAssembly.Exception) || host.exports.exception_get_active() === 0) return cause;
  try {
    return new NetWasmManagedError(name, { cause, managedType: host.exports.exception_get_active_type_id() });
  } finally {
    host.exports.exception_clear_active();
  }
}
