// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The task an asynchronous [JSExport] returned, in a generated host: a promise of its result. `host` is the running
// instance. `names` are the export's helpers, and `lift` reads the result, or is null for none.

import { isEngineCrash } from "./engine-crash.mjs";
import { abandonOnAbort } from "./host-call-signal.mjs";
import { exceptionReader } from "./host-exception-payloads.mjs";
import { observeManagedAsyncExport } from "./managed-async-export-observer.mjs";

export function observeTask(host, name, names, task, signal, lift) {
  // A crash while the task is read is the module's too.
  const read = helper => {
    try { return host.exports[helper](task); } catch (cause) {
      if (isEngineCrash(cause)) host.fail(cause);
      throw cause;
    }
  };
  return abandonOnAbort(signal, observeManagedAsyncExport({
    name,
    readStatus: () => read(names.status),
    readResult: () => lift === null ? undefined : lift(read(names.result)),
    // A module the engine stopped is not entered again.
    complete: () => host.crashed ? undefined : exceptionReader(host)(read(names.complete)),
    takeExportFailure: () => host.errors?.takeExportFailure() ?? null,
    watch(completed) {
      read(names.watch);
      const watched = host.watchedTasks ??= new Map();
      watched.set(task, completed);
      return () => { watched.delete(task); };
    },
    registerAbort(abort) {
      host.pendingExports.add(abort);
      return () => { host.pendingExports.delete(abort); };
    },
  }));
}

// The service a watched task calls as it completes. Its C# code is still running, so the promise is settled after that.
export function taskCompleted(host) {
  return task => {
    // A module the engine stopped is not entered again: the end of its session settles what is left.
    queueMicrotask(() => { if (host.ended === undefined) host.watchedTasks?.get(task)?.(); });
  };
}
