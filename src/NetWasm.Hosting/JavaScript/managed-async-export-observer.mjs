// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";
import { isStackExhaustion } from "./stack-exhaustion.mjs";

// The promise of a managed task's result. A task that still runs is watched: `watch` has the given action run once the task
// has completed, and returns the action that ends the watch.
export function observeManagedAsyncExport({
  name,
  readStatus,
  readResult,
  complete,
  watch,
  registerAbort = () => () => {},
  takeExportFailure = () => null,
}) {
  if (typeof name !== "string" || name.length === 0
      || [readStatus, readResult, complete, watch, registerAbort, takeExportFailure]
        .some(action => typeof action !== "function")) {
    throw new TypeError("managed async export observation actions are invalid");
  }

  return new Promise((resolve, reject) => {
    let settled = false;
    let watching = false;
    let endWatch = () => {};
    let unregister = () => {};
    let registered = false;
    let abortRequested = false;
    let abortReason;

    async function finish(success, value, captureFailure = false) {
      if (settled) return;
      settled = true;
      const failures = [];
      let completion;
      const releaseActions = [
        endWatch,
        unregister,
        () => { completion = complete(); },
      ];
      for (const release of releaseActions) {
        try { release(); } catch (cause) { failures.push(cause); }
      }
      try {
        const managed = await completion;
        if (captureFailure && managed != null) value = new NetWasmManagedError(name, { managed });
        // A fault from a JavaScript error rejects with that error, as on .NET's browser runtime.
        const offered = takeExportFailure();
        if (captureFailure && offered !== null) value = offered.value;
      } catch (cause) {
        failures.push(cause);
      }
      if (failures.length !== 0) {
        if (!success) failures.unshift(value);
        reject(new NetWasmManagedError(name, {
          cause: new AggregateError(failures, "managed async export cleanup failed"),
        }));
      } else if (success) {
        resolve(value);
      } else {
        reject(value);
      }
    }

    function settle() {
      if (settled) return;
      try {
        const status = readStatus();
        if (status === 0) {
          // A late notice of an earlier task with this handle changes nothing.
          if (watching) return;
          watching = true;
          endWatch = watch(settle);
        } else if (status === 1) {
          finish(true, readResult());
        } else if (status === 2) {
          finish(false, new NetWasmManagedError(name), true);
        } else if (status === 3) {
          finish(false, new DOMException("managed operation was canceled", "AbortError"));
        } else {
          finish(false, new NetWasmHostError("managed async export status is invalid"));
        }
      } catch (cause) {
        finish(false, cause instanceof WebAssembly.RuntimeError || isStackExhaustion(cause)
          ? cause
          : new NetWasmManagedError(name, { cause }));
      }
    }

    try {
      const releaseRegistration = registerAbort(reason => {
        if (registered) finish(false, reason);
        else {
          abortRequested = true;
          abortReason = reason;
        }
      });
      if (typeof releaseRegistration !== "function") {
        throw new TypeError("managed async export observation registration is invalid");
      }
      unregister = releaseRegistration;
      registered = true;
      if (abortRequested) finish(false, abortReason);
      else settle();
    } catch (cause) {
      finish(false, new NetWasmManagedError(name, { cause }));
    }
  });
}
