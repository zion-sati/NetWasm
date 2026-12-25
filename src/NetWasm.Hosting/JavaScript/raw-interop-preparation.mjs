// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createInteropBuiltinServiceModule } from "./interop-builtin-service-module.mjs";
import { resolveJavaScriptImport } from "./javascript-import-resolver.mjs";
import { createInteropStatusService } from "./interop-status-service.mjs";
import { createInteropDirectService } from "./interop-direct-service.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";
import {
  bindInteropExecutionInstance,
  closeInteropExecution,
  prepareInteropExecution,
} from "./interop-execution-preparation.mjs";
import { importedFunctionName, parseInteropManifest } from "./interop-manifest-reader.mjs";
import {
  createManagedInteropExport,
} from "./managed-interop-export.mjs";
import { createExportDepthGuard } from "./export-depth-guard.mjs";
import { isEngineCrash } from "./engine-crash.mjs";
import { NetWasmExitError, NetWasmHostError } from "./managed-errors.mjs";
import { createManagedExceptionReporter } from "./managed-exception-reporter.mjs";
import { parseStackTraceSymbols } from "./stack-trace-symbol-reader.mjs";
import { endProgram } from "./host-program-end.mjs";
import { registerStackTraceSymbols } from "./stack-trace-symbol-registrar.mjs";
import { createTargetAdapter } from "./target-adapter.mjs";
import { resolveInteropMemory } from "./interop-memory-resolver.mjs";
import { observeManagedAsyncExport } from "./managed-async-export-observer.mjs";
import { createManagedExceptionCapture } from "./managed-exception-capture.mjs";
import { createManagedExceptionPayloadConsumer } from "./managed-exception-payload-consumer.mjs";
import { createManagedExceptionTypeResolver } from "./managed-exception-type-resolver.mjs";
import { createValueArrayStaging } from "./value-array-staging.mjs";

const builtinModule = "netwasm.host.v1";
const exceptionReporters = new WeakMap();

export function prepareNetWasmInterop({
  manifest,
  runtimeModules,
  builtinServices = {},
  consumerModules = {},
  diagnosticArtifacts,
  managedExceptionReporting = {},
  assertAsyncDeliveryAvailable = () => {},
  assertAvailable = () => {},
  observeAsyncFailure = () => {},
  observeAsyncCompletion = () => {},
  observeImportCall,
  stackTraceSymbols,
}) {
  return prepareParsedNetWasmInterop({
    manifest,
    runtimeModules,
    builtinServices,
    consumerModules,
    diagnosticArtifacts,
    managedExceptionReporting,
    assertAsyncDeliveryAvailable,
    assertAvailable,
    observeAsyncFailure,
    observeAsyncCompletion,
    observeImportCall,
    parsedStackTraceSymbols: parseStackTraceSymbols(stackTraceSymbols),
  });
}

export function prepareRawNetWasmInterop(options) {
  const preparation = prepareNetWasmInterop(options);
  const exceptionReporter = exceptionReporters.get(preparation);
  return Object.freeze({
    imports: preparation.imports,
    bindInstance(instance) {
      return bindInteropExecutionInstance({ preparation, instance });
    },
    close(reason) {
      closeInteropExecution({ preparation }, reason);
    },
    consumeTerminalEvent() {
      return exceptionReporter.consumeTerminalEvent();
    },
    drainTerminalReports() {
      return exceptionReporter.drain();
    },
  });
}

export function prepareParsedNetWasmInterop({
  manifest,
  runtimeModules,
  builtinServices = {},
  consumerModules = {},
  diagnosticArtifacts,
  managedExceptionReporting = {},
  assertAsyncDeliveryAvailable = () => {},
  assertAvailable = () => {},
  observeAsyncFailure = () => {},
  observeAsyncCompletion = () => {},
  // Told of each import the program calls (a page's idle collection learns the program ran); absent, imports run
  // unwrapped.
  observeImportCall,
  parsedStackTraceSymbols,
}) {
  if (typeof assertAsyncDeliveryAvailable !== "function"
      || typeof assertAvailable !== "function" || typeof observeAsyncFailure !== "function" || typeof observeAsyncCompletion !== "function"
      || (observeImportCall !== undefined && typeof observeImportCall !== "function")) {
    throw new TypeError("managed interop lifetime actions are invalid");
  }
  const contract = parseInteropManifest(manifest);
  if (Object.hasOwn(consumerModules, builtinModule)) {
    throw new NetWasmHostError(
      "NetWasm built-in modules cannot be supplied by a consumer");
  }

  const handles = createInteropHandleTable();
  const errors = createJavaScriptErrorChannel(handles);
  // Terminal events of exceptions an export's catch offered back to JavaScript, whose enriched report is dropped too.
  const offeredEvents = new Set();
  const pendingAsyncOperations = new Map();
  const pendingAsyncExports = new Set();
  const enterExport = createExportDepthGuard();
  let closed = false;
  // What the engine threw when it stopped the module midway, or how the program ended: nothing enters the module again.
  let crash;
  const observeFailure = cause => {
    if (isEngineCrash(cause)) crash ??= cause;
    observeAsyncFailure(cause);
  };
  // The imports on the stack; a subscription callback reads the count.
  const activity = { active: 0 };
  let deferred;
  let staging;
  let exceptionReporter;
  let consumeExceptionPayload;
  const preparation = prepareInteropExecution({
    createImports(readers) {
      deferred = readers;
      staging = createValueArrayStaging({
        getInstance: readers.readInstance,
        getMemory: readers.readMemory,
        runtimeModules,
        target: contract.target,
      });
      exceptionReporter = createManagedExceptionReporter({
        getMemory: readers.readMemory,
        stringDataOffset: contract.targetLayout.stringDataOffset,
        maximumReportedMessageLength:
          managedExceptionReporting.maximumMessageLength ?? Number.POSITIVE_INFINITY,
        // A JSException a synchronous export's catch offered goes back to JavaScript as its original error, as on
        // .NET's browser runtime, so it is no unhandled managed exception to report.
        reportImmediate: event => {
          if (errors.hasExportFailure()) {
            offeredEvents.add(event.eventId);
            return;
          }
          (managedExceptionReporting.reportImmediate ?? (event =>
            console.error(`Managed exception event ${event.eventId}: type #${event.typeId}: ${event.message ?? "<no stored message>"}${event.messageTruncated ? " (message truncated by host policy)" : ""}; resolving type name${event.stackTrace ? `\n${event.stackTrace}` : ""}`)))(event);
        },
        reportEnriched: event => {
          if (offeredEvents.delete(event.eventId)) return;
          (managedExceptionReporting.reportEnriched ?? (event =>
            console.error(`Managed exception event ${event.eventId}: ${event.typeName}${event.stackTrace ? `\n${event.stackTrace}` : ""}`)))(event);
        },
        loadArtifacts: loadDiagnosticArtifacts,
        stackTraceSymbols: parsedStackTraceSymbols,
      });
      const captureException = createManagedExceptionCapture({
        getMemory: readers.readMemory,
        stringDataOffset: contract.targetLayout.stringDataOffset,
        acquireHandle: handles.acquire,
        stackTraceSymbols: parsedStackTraceSymbols,
      });
      consumeExceptionPayload = createManagedExceptionPayloadConsumer({
        getHandle: handles.get,
        releaseHandle: handles.release,
        resolveType: createManagedExceptionTypeResolver({
          loadArtifacts: loadDiagnosticArtifacts,
        }),
      });
      const builtins = createInteropBuiltinServiceModule({
        builtinServices: {
          ...builtinServices,
          capture_managed_exception_v1: captureException,
          raise_terminal_exception: endProgram(exceptionReporter, cause => {
            crash ??= cause;
            observeAsyncFailure(cause);
          }),
        },
        consumerModules,
        contract,
        createStatusService: (descriptor, service) => createStatusService(
          descriptor, service, readers),
        errors,
        exceptionReporter,
        handles,
        readInstance: readers.readInstance,
        readMemory: readers.readMemory,
      });
      const imports = { ...runtimeModules, [builtinModule]: builtins };
      // The final module calls an import module's functions as they are; the
      // engine reports any function the module lacks when it instantiates.
      for (const module of contract.importModules ?? []) {
        const serviceModule = consumerModules[module];
        if (serviceModule === null || typeof serviceModule !== "object") {
          throw new NetWasmHostError(`missing host module ${module}`);
        }
        imports[module] = { ...serviceModule };
      }
      for (const descriptor of contract.imports) {
        if (descriptor.module === builtinModule) {
          continue;
        }
        const functionName = importedFunctionName(descriptor);
        const service = observed(resolveJavaScriptImport(consumerModules[descriptor.module], functionName));
        if (service === null) {
          throw new NetWasmHostError(
            `missing host service ${descriptor.module}.${functionName}`);
        }
        imports[descriptor.module] ??= {};
        imports[descriptor.module][descriptor.name] = createStatusService(
          descriptor, service, readers);
      }
      return imports;
    },
    resolveMemory(instance) {
      return resolveInteropMemory({ instance, runtimeModules, target: contract.target });
    },
    bindInstance() {
      const instance = deferred.readInstance();
      const memory = deferred.readMemory();
      const targetAdapter = createTargetAdapter(contract.target, memory);
      const runtime = runtimeModules["netwasm.runtime.v1"];
      if (runtime != null) {
        registerStackTraceSymbols(
          runtime,
          memory,
          parsedStackTraceSymbols,
          targetAdapter);
      }
      const managedExports = {};
      for (const managedExport of contract.exports) {
        if (typeof instance.exports[managedExport.name] !== "function") {
          throw new NetWasmHostError(
            `managed export ${managedExport.name} is unavailable`);
        }
        if (managedExport.asyncReturn != null) {
          for (const helper of [managedExport.statusExport, managedExport.completeExport,
            managedExport.resultExport].filter(Boolean)) {
            if (typeof instance.exports[helper] !== "function") {
              throw new NetWasmHostError(
                `managed async export helper ${helper} is unavailable`);
            }
          }
        }
        managedExports[managedExport.name] = createManagedInteropExport({
          consumeExceptionPayload,
          descriptor: managedExport,
          instance,
          exceptionReporter,
          getMemory: deferred.readMemory,
          handles,
          target: contract.target,
          targetLayout: contract.targetLayout,
          assertAvailable() {
            // The session knows why it ended, so its answer comes first.
            assertAvailable();
            if (closed) throw new NetWasmHostError("NetWasm export session is closed");
          },
          enterExport,
          observeCrash: observeFailure,
          staging,
          takeExportFailure: errors.takeExportFailure,
          observeAsyncExport(request) {
            return observeManagedAsyncExport({
              ...request,
              complete: () => crash === undefined ? request.complete() : undefined,
              takeExportFailure: errors.takeExportFailure,
              registerAbort(abort) {
                pendingAsyncExports.add(abort);
                return () => { pendingAsyncExports.delete(abort); };
              },
            });
          },
        });
      }
      for (const callback of contract.callbacks ?? []) {
        if (typeof instance.exports[callback.exportName] !== "function") {
          throw new NetWasmHostError(
            `managed callback ${callback.exportName} is unavailable`);
        }
      }
      for (const asyncImport of contract.imports.filter(
        descriptor => descriptor.asyncReturn != null)) {
        for (const helper of [asyncImport.resolveExport, asyncImport.rejectExport,
          asyncImport.cancelExport]) {
          if (typeof instance.exports[helper] !== "function") {
            throw new NetWasmHostError(
              `managed async import helper ${helper} is unavailable`);
          }
        }
      }
      return { instance, exports: managedExports, handles, adapter: targetAdapter };
    },
    close(reason) {
      closed = true;
      if (isEngineCrash(reason) || reason instanceof NetWasmExitError) crash ??= reason;
      const cause = crash ?? reason;
      const releaseActions = [
        ...(crash !== undefined ? [] : [...pendingAsyncOperations.values()].map(operation => () => operation.cancel())),
        ...[...pendingAsyncExports].map(abort => () =>
          abort(new NetWasmHostError("NetWasm export session is closed", { cause }))),
        () => handles.dispose(),
      ];
      pendingAsyncOperations.clear();
      pendingAsyncExports.clear();
      const failures = [];
      for (const release of releaseActions) {
        try { release(); } catch (cause) { failures.push(cause); }
      }
      if (failures.length !== 0) {
        throw new AggregateError(failures, "NetWasm interop cleanup failed");
      }
    },
  });
  exceptionReporters.set(preparation, exceptionReporter);
  return preparation;

  async function loadDiagnosticArtifacts() {
    if (typeof diagnosticArtifacts === "function") return diagnosticArtifacts();
    return diagnosticArtifacts ?? null;
  }

  // The resolved import, reporting each call to the import observer first.
  function observed(service) {
    if (service === null || observeImportCall === undefined) return service;
    return function (...parameters) {
      observeImportCall();
      return service.apply(this, parameters);
    };
  }

  function createStatusService(descriptor, service, readers) {
    if (descriptor.call === "direct") {
      return createInteropDirectService({ descriptor, service, activity, errors });
    }
    const invoke = createInteropStatusService({
      assertAsyncDeliveryAvailable,
      callbacks: contract.callbacks ?? [],
      descriptor,
      errors,
      exceptionReporter,
      getInstance: readers.readInstance,
      getMemory: readers.readMemory,
      handles,
      isClosed: readers.isClosed,
      pendingAsyncOperations,
      observeAsyncFailure: observeFailure,
      service,
      staging,
      statusAbi: contract.statusAbi,
      target: contract.target,
      targetLayout: contract.targetLayout,
    }, error => { if (!closed) observeAsyncCompletion(error); }, () => activity.active !== 0);
    // The call's own arguments pass straight through, so an import's call allocates no array here.
    return Object.freeze({
      interopImport() {
        activity.active++;
        try { return Reflect.apply(invoke, undefined, arguments); }
        finally { activity.active--; }
      },
    }.interopImport);
  }
}

export function bindNetWasmInterop({ preparation, instance }) {
  const boundary = bindInteropExecutionInstance({ preparation, instance });
  return {
    ...boundary,
    dispose() { closeInteropExecution({ preparation }); },
  };
}

export function disposeNetWasmInterop({ preparation }) {
  closeInteropExecution({ preparation });
}
