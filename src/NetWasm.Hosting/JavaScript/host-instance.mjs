// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// One running instance of a generated host: what its import and export lines work on, and how it ends. The generated
// module gives the lines, and the session that opens the instance gives its lifetime.

import { isEngineCrash } from "./engine-crash.mjs";
import { createExportDepthGuard } from "./export-depth-guard.mjs";
import { createErrorServices } from "./host-error-services.mjs";
import { createStringServices } from "./host-string-services.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { createManagedExceptionCapture } from "./managed-exception-capture.mjs";
import { createManagedExceptionPayloadConsumer } from "./managed-exception-payload-consumer.mjs";
import { createManagedExceptionReporter } from "./managed-exception-reporter.mjs";
import { createManagedExceptionTypeResolver } from "./managed-exception-type-resolver.mjs";

// `program` is what the generator wrote: createImports, createWasiImports, createExports, the memory export's name and the
// string layout. `wasi` is what its WASI imports work on.
// `lifetime` is the session's: whether the instance may be called, and who hears of a failure and of outside work done.
export function createHostInstance(program, { modules, wasi, lifetime, output, observeImport, loadArtifacts, pieceSource, stackTraceSymbols }) {
  const { stringLengthOffset, stringDataOffset } = program;
  const handles = createInteropHandleTable();
  const errors = createJavaScriptErrorChannel(handles);
  // Terminal events of exceptions an export's catch offered back to JavaScript, whose later report is dropped too.
  const offeredEvents = new Set();
  // Undefined until the instance exists: the program may import a function that needs it only once it runs.
  const getMemory = () => host.memory;
  let closed = false;
  // What stopped the module midway: an engine crash, the program's own end or a failed function of the app that serves
  // WASI. Nothing enters it again.
  let crash;
  let turning = false;
  const assertEnterable = () => {
    if (closed) throw new NetWasmHostError("NetWasm export session is closed");
    if (host.serving !== undefined) {
      throw new NetWasmHostError(`the program cannot be called while it waits for ${host.serving}`);
    }
  };

  const host = {
    // Set when a C# delegate first belongs to JavaScript.
    callbackRegistry: undefined,
    // What ends with the instance, added by the parts of the host the program loads.
    closing: [],
    crashed: false,
    enterExport: createExportDepthGuard(),
    errors,
    exports: undefined,
    handles,
    // Set when C# first gives JavaScript a managed object as a value.
    managedValues: undefined,
    // The WASI function of the app that C# is waiting for, while it runs.
    serving: undefined,
    memory: undefined,
    // What the program can wait for. Undefined for a program that cannot wait.
    waits: undefined,
    pendingExports: new Set(),
    pendingImports: new Map(),
    // The running tasks of async exports, by handle, each with what settles its promise. Set when there is a first one.
    watchedTasks: undefined,
    // Set when a program first asks for one of its pieces, from where they come from.
    pieces: undefined,
    pieceSource,
    assertAvailable() {
      // The session knows why it ended, so its answer comes first.
      lifetime.assertAvailable();
      assertEnterable();
    },
    // For what enters the module by itself, which it may do while the program starts.
    assertDeliverable() {
      lifetime.assertAsyncDeliveryAvailable();
      assertEnterable();
    },
    // Runs an action that enters the module from outside a call, such as a settled promise.
    deliver(action) {
      let failure;
      try {
        lifetime.assertAsyncDeliveryAvailable();
        action();
      } catch (cause) {
        failure = cause ?? new Error();
        host.fail(failure);
      }
      if (!closed) lifetime.observeAsyncCompletion(failure);
    },
    fail(cause) {
      if (isEngineCrash(cause)) stop(cause);
      lifetime.observeAsyncFailure(cause);
    },
    // Ends the session of a program that stops in the middle of a call.
    halt(cause) {
      stop(cause);
      lifetime.observeAsyncFailure(cause);
    },
    // Ends the managed handle of something JavaScript no longer has. A program that ended has none left.
    releaseManaged(handle) {
      if (!closed && !host.crashed) host.exports.handle_release(handle);
    },
    // Runs what an export call queued. Each export's line ends with it.
    turn: lifetime.turn,
    // Runs what C# delegates queued, once the code that called them has returned to JavaScript.
    turnLater() {
      if (turning) return;
      turning = true;
      queueMicrotask(() => {
        turning = false;
        lifetime.turn();
      });
    },
  };
  const stop = cause => {
    crash ??= cause;
    host.crashed = true;
  };
  host.reporter = createManagedExceptionReporter({
    getMemory,
    stringDataOffset,
    // A JSException an export's catch offered goes back to JavaScript as its original error, so it is no unhandled
    // managed exception to report.
    reportImmediate(event) {
      if (errors.hasExportFailure()) offeredEvents.add(event.eventId);
      else output.reportImmediate(event);
    },
    reportEnriched(event) {
      if (!offeredEvents.delete(event.eventId)) output.reportEnriched(event);
    },
    loadArtifacts,
    stackTraceSymbols,
  });
  host.readException = createManagedExceptionPayloadConsumer({
    getHandle: handles.get,
    releaseHandle: handles.release,
    resolveType: createManagedExceptionTypeResolver({ loadArtifacts }),
  });
  const services = {
    ...host.reporter.importObject,
    ...createStringServices(host, stringLengthOffset, stringDataOffset),
    ...createErrorServices(host),
    capture_managed_exception_v1: createManagedExceptionCapture({
      getMemory, stringDataOffset, acquireHandle: handles.acquire, stackTraceSymbols,
    }),
  };

  const imports = { ...program.createImports(host, { modules, services, observeImport }), ...program.createWasiImports(host, wasi) };
  return Object.freeze({
    imports,
    waits: host.waits,
    bindInstance(instance) {
      host.exports = instance.exports;
      host.memory = instance.exports[program.memoryExport];
      return { exports: program.createExports(host) };
    },
    close(reason) {
      closed = true;
      if (isEngineCrash(reason)) stop(reason);
      const ending = new NetWasmHostError("NetWasm export session is closed", { cause: crash ?? reason });
      const actions = [
        ...(crash === undefined ? host.pendingImports.values() : []),
        ...[...host.pendingExports].map(abort => () => abort(ending)),
        ...host.closing,
        handles.dispose,
      ];
      host.pendingImports.clear();
      host.pendingExports.clear();
      const failures = [];
      for (const action of actions) {
        try { action(); } catch (cause) { failures.push(cause); }
      }
      if (failures.length !== 0) throw new AggregateError(failures, "NetWasm interop cleanup failed");
    },
    consumeTerminalEvent: host.reporter.consumeTerminalEvent,
    drainTerminalReports: host.reporter.drain,
  });
}
