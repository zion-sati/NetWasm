// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import {
  NetWasmHostError,
  NetWasmManagedError,
} from "./managed-errors.mjs";
import { normalizeInteropHandle } from "./interop-handle-table.mjs";
import {
  isAbiType,
  isHandleValueAbiType,
  isHostObject,
  isTransferAbiType,
  isValueArrayAbiType,
  nullableRecord,
  nullableUnderlying,
  requireHandleValue,
  valueArrayConstructor,
} from "./interop-abi-types.mjs";
import {
  managedInteropMemoryOffset,
  readString,
  readValueArray,
} from "./managed-interop-memory-codec.mjs";
import {
  readScalarValue,
  scalarLifter,
  scalarLowerer,
} from "./interop-scalar-codec.mjs";
import { observeManagedAsyncExport } from "./managed-async-export-observer.mjs";
import { isEngineCrash } from "./engine-crash.mjs";
import { isStackExhaustion } from "./stack-exhaustion.mjs";

const requestKeys = [
  "descriptor", "exceptionReporter", "getMemory", "handles", "instance", "target", "targetLayout",
];
const optionalRequestKeys = new Set([
  "assertAvailable", "consumeExceptionPayload", "enterExport", "observeAsyncExport",
  "observeCrash", "staging", "takeExportFailure",
]);

// A host without the runtime's allocator, such as a test of other values, takes no number array. It stages
// nothing, so nothing of it is ever discarded.
const unavailableValueArrayStaging = Object.freeze({
  stage() { throw new NetWasmHostError("this host does not stage number arrays"); },
});

export function createManagedExports(instance, exportNames) {
  if (!(instance instanceof WebAssembly.Instance)) {
    throw new TypeError("instance must be a WebAssembly.Instance");
  }
  if (!Array.isArray(exportNames)) {
    throw new TypeError("exportNames must be an array");
  }
  const boundary = {};
  for (const name of exportNames) {
    if (typeof instance.exports[name] !== "function") {
      throw new TypeError(`managed export '${name}' is not a function`);
    }
    boundary[name] = createLowLevelManagedExport(instance, name);
  }
  return Object.freeze(boundary);
}

export function createManagedInteropExport(request) {
  assertExactDataObject(request, requestKeys, "managed interop export request");
  const {
    descriptor,
    exceptionReporter,
    getMemory,
    handles,
    instance,
    target,
    targetLayout,
    assertAvailable = () => {},
    observeAsyncExport = observeManagedAsyncExport,
    observeCrash = () => {},
    enterExport = () => () => {},
    consumeExceptionPayload,
    takeExportFailure = () => null,
  } = request;
  if (typeof assertAvailable !== "function" || typeof observeAsyncExport !== "function"
      || typeof enterExport !== "function" || typeof observeCrash !== "function"
      || typeof takeExportFailure !== "function") {
    throw new TypeError("managed interop export lifetime actions are invalid");
  }
  if (request.staging !== undefined && (request.staging === null || typeof request.staging !== "object"
      || typeof request.staging.stage !== "function" || typeof request.staging.discard !== "function")) {
    throw new TypeError("managed interop export number-array staging is invalid");
  }
  const staging = request.staging ?? unavailableValueArrayStaging;
  if (descriptor === null || typeof descriptor !== "object" || Array.isArray(descriptor)
      || !Array.isArray(descriptor.parameters) || typeof descriptor.name !== "string") {
    throw new TypeError("managed interop export descriptor is invalid");
  }
  if (descriptor.asyncReturn != null && typeof consumeExceptionPayload !== "function") {
    throw new TypeError("managed async export payload consumer is required");
  }
  if (instance === null || typeof instance !== "object" || Array.isArray(instance)
      || instance.exports === null || typeof instance.exports !== "object") {
    throw new TypeError("managed interop export instance is invalid");
  }
  if (exceptionReporter === null || typeof exceptionReporter !== "object"
      || typeof exceptionReporter.consumeTerminalEvent !== "function") {
    throw new TypeError("managed interop exception reporter is invalid");
  }
  if (typeof getMemory !== "function" || handles === null || typeof handles !== "object"
      || typeof handles.acquire !== "function" || typeof handles.release !== "function") {
    throw new TypeError("managed interop export memory services are invalid");
  }
  // The signature is read once: a descriptor changed after this point changes nothing, and each parameter's
  // lowering and the result's lifting are chosen here rather than on every call.
  const signature = Object.freeze({ ...descriptor, parameters: Object.freeze([...descriptor.parameters]) });
  const { name, parameters } = signature;
  const lowerings = parameters.map(argumentLowering);
  const liftReturn = signature.result === "void" ? null : resultLifting(signature.result);
  // A JSException holding a JavaScript error leaves the export's catch having offered that error, which is
  // thrown in place of the managed failure, as .NET's browser runtime gives the error back.
  const offeredOr = failure => {
    const offered = takeExportFailure();
    return offered === null ? failure : offered.value;
  };
  // Throws the error a failed call raises, or returns the managed failure an asynchronous export rejects with.
  const callFailure = cause => {
    if (cause instanceof NetWasmHostError || cause instanceof NetWasmManagedError) {
      throw offeredOr(cause);
    }
    if (cause instanceof WebAssembly.RuntimeError) {
      const terminalEvent = exceptionReporter.consumeTerminalEvent();
      // The reporter gives undefined when the trap had no managed exception behind it.
      if (terminalEvent != null) {
        instance.exports.exception_clear_active();
        throw offeredOr(new NetWasmManagedError(name, {
          cause,
          managedType: terminalEvent.typeId,
        }));
      }
      observeCrash(cause);
      throw cause;
    }
    // The engine's error for a call stack that ran out, which no managed code threw, reaches the caller as a trap does.
    if (isStackExhaustion(cause)) {
      observeCrash(cause);
      throw cause;
    }
    return offeredOr(new NetWasmManagedError(name, { cause }));
  };
  // A crash while an asynchronous export's task is read is the module's too.
  const readTask = read => {
    try {
      return read();
    } catch (cause) {
      if (isEngineCrash(cause)) observeCrash(cause);
      throw cause;
    }
  };
  if (signature.asyncReturn == null) {
    const direct = createDirectExport({
      assertAvailable, callFailure, enterExport, getMemory, handles, instance, liftReturn, lowerings, name,
      parameterCount: parameters.length, target, targetLayout,
    });
    if (direct !== null) return direct;
  }

  const invoke = createLowLevelManagedExport(instance, name);
  return Object.freeze((...values) => {
    assertAvailable();
    // An asynchronous export takes a trailing { signal }, as a worker call does.
    const hasOptions = signature.asyncReturn != null && values.length === parameters.length + 1;
    const arguments_ = hasOptions ? values.slice(0, -1) : values;
    if (arguments_.length > parameters.length) {
      throw new NetWasmHostError(
        `managed export ${name} received an invalid argument count`);
    }
    // As on .NET's browser runtime, an argument left out is undefined, which crosses as its parameter's default.
    while (arguments_.length < parameters.length) arguments_.push(undefined);
    const signal = hasOptions ? readCallSignal(values.at(-1)) : null;
    if (signal?.aborted) return Promise.reject(signal.reason);
    // A JavaScript import may call back into an export while managed frames are live.
    const leaveExport = enterExport();
    const argumentHandles = [];
    const objectHandles = [];
    const stagedBlocks = [];
    let invoked = false;
    let result;
    try {
      const wasmArguments = lowerPlannedArguments(
        parameters, lowerings, arguments_, handles, argumentHandles, objectHandles, staging, stagedBlocks);
      invoked = true;
      const value = invoke(...wasmArguments);
      if (signature.asyncReturn != null) {
        const normalizedHandle = normalizeInteropHandle(value);
        result = abandonOnAbort(signal, observeAsyncExport({
          name,
          readStatus: () => readTask(() => instance.exports[signature.statusExport](normalizedHandle)),
          // The completed task's result is read as a synchronous export's is.
          readResult: () => liftReturn === null ? undefined : liftReturn(
            readTask(() => instance.exports[signature.resultExport](normalizedHandle)),
            getMemory, handles, target, targetLayout),
          complete: () => consumeExceptionPayload(
            readTask(() => instance.exports[signature.completeExport](normalizedHandle))),
        }));
      } else {
        result = liftReturn === null
          ? undefined
          : liftReturn(value, getMemory, handles, target, targetLayout);
      }
    } catch (cause) {
      const managedFailure = callFailure(cause);
      if (signature.asyncReturn != null) result = Promise.reject(managedFailure);
      else throw managedFailure;
    } finally {
      for (const handle of argumentHandles) handles.release(handle);
      // A JSObject argument's handle belongs to its managed wrapper once the call starts, and a staged number
      // array's block to the managed code that copies and frees it.
      if (!invoked) {
        for (const handle of objectHandles) handles.release(handle);
        for (const block of stagedBlocks) staging.discard(block);
      }
      leaveExport();
    }
    return result;
  });
}

// How an argument crosses into managed code: as one Wasm value with no handle,
const scalarArgument = 0;
// as two, its presence and its value,
const nullableArgument = 1;
// as a handle released when the call ends (a string, or a handle value managed code converts),
const transientArgument = 2;
// as a handle a JSObject's managed wrapper owns once the call starts,
const objectArgument = 3;
// or as two, its staged elements' address and its length.
const valueArrayArgument = 4;

// Each ABI type's lowering, built once. Only ABI types are kept, so other names cannot grow the cache.
const argumentLowerings = new Map();

function argumentLowering(type) {
  let lowering = argumentLowerings.get(type);
  if (lowering === undefined) {
    lowering = createArgumentLowering(type);
    if (isAbiType(type)) argumentLowerings.set(type, lowering);
  }
  return lowering;
}

function createArgumentLowering(type) {
  if (isValueArrayAbiType(type)) return Object.freeze({ kind: valueArrayArgument, lower: null });
  const underlying = nullableUnderlying(type);
  if (underlying !== null) return Object.freeze({ kind: nullableArgument, lower: scalarLowerer(underlying) });
  // Managed code converts the value through its handle, which is released after the call.
  if (isHandleValueAbiType(type)) {
    return Object.freeze({
      kind: transientArgument,
      lower(value, handles) {
        requireHandleValue(type, value);
        return value === null || value === undefined ? 0 : handles.acquire(value);
      },
    });
  }
  if (type === "object") {
    return Object.freeze({
      kind: objectArgument,
      lower(value, handles) {
        if (value === null || value === undefined) return 0;
        if (!isHostObject(value)) {
          throw new NetWasmHostError("JSObject value must be an object, function, or null");
        }
        return handles.acquire(value);
      },
    });
  }
  // A string is all that is left to transfer through a handle: number arrays are staged.
  if (type === "string") {
    return Object.freeze({
      kind: transientArgument,
      lower(value, handles) {
        if (value === null || value === undefined) return 0;
        if (typeof value !== "string") {
          throw new NetWasmHostError("string value must be a string or null");
        }
        return handles.acquire(value);
      },
    });
  }
  // Any other type is a scalar's, or fails as lowerScalar does when a value is lowered as one.
  return Object.freeze({ kind: scalarArgument, lower: scalarLowerer(type) });
}

// Shared with callbacks, which take and return the same values. A nullable
// argument crosses as two Wasm values, its presence and its value, and a number
// array as two, its staged elements' address and its length.
export function lowerArguments(types, values, handles, argumentHandles, objectHandles, staging, stagedBlocks) {
  return lowerPlannedArguments(types, null, values, handles, argumentHandles, objectHandles, staging, stagedBlocks);
}

// Lowers each value by its type's lowering, taken from the plan when there is one. A value past the plan's
// parameters is lowered by its type, as lowerArguments does: an undefined type fails as a scalar would.
function lowerPlannedArguments(
  types, lowerings, values, handles, argumentHandles, objectHandles, staging, stagedBlocks) {
  const wasmArguments = [];
  for (let index = 0; index < values.length; index++) {
    const value = values[index];
    const { kind, lower } = lowerings !== null && index < lowerings.length
      ? lowerings[index]
      : argumentLowering(types[index]);
    switch (kind) {
      case valueArrayArgument: {
        const staged = staging.stage(types[index], value);
        stagedBlocks.push(staged[0]);
        wasmArguments.push(...staged);
        break;
      }
      case nullableArgument:
        wasmArguments.push(isPresent(value), lower(value));
        break;
      case transientArgument: {
        const handle = lower(value, handles);
        if (handle !== 0) argumentHandles.push(handle);
        wasmArguments.push(handle);
        break;
      }
      case objectArgument: {
        const handle = lower(value, handles);
        if (handle !== 0) objectHandles.push(handle);
        wasmArguments.push(handle);
        break;
      }
      default:
        wasmArguments.push(lower(value));
    }
  }
  return wasmArguments;
}

function isPresent(value) {
  return value === null || value === undefined ? 0 : 1;
}

// The most Wasm values an export takes on the direct path; one that takes more is called as any other.
const directSlotLimit = 4;

// A synchronous export with no number array. Each Wasm value is lowered into a local and the export is called with
// them, so a call allocates nothing of its own; a handle is found again from its slot when the call ends. Everything
// a call keeps is in its own frame, so a call re-entered from an import shares nothing with the call outside it.
function createDirectExport({
  assertAvailable, callFailure, enterExport, getMemory, handles, instance, liftReturn, lowerings, name,
  parameterCount, target, targetLayout,
}) {
  if (lowerings.some(lowering => lowering.kind === valueArrayArgument)) return null;
  const slots = [];
  lowerings.forEach(({ kind, lower }, parameter) => {
    if (kind === nullableArgument) {
      slots.push({ parameter, kind: scalarArgument, lower: isPresent });
      slots.push({ parameter, kind: scalarArgument, lower });
    } else {
      slots.push({ parameter, kind, lower });
    }
  });
  if (slots.length > directSlotLimit) return null;
  const count = slots.length;
  while (slots.length < directSlotLimit) slots.push({ parameter: 0, kind: scalarArgument, lower: null });
  // Which slots hold a handle, by kind, one bit a slot.
  let transientSlots = 0;
  let objectSlots = 0;
  slots.forEach((slot, index) => {
    if (slot.kind === transientArgument) transientSlots |= 1 << index;
    if (slot.kind === objectArgument) objectSlots |= 1 << index;
  });
  const [p0, p1, p2, p3] = slots.map(slot => slot.parameter);
  const [l0, l1, l2, l3] = slots.map(slot => slot.lower);
  // A method, as the arrow functions it stands for: it cannot be constructed and has no prototype.
  return Object.freeze({
    managedExport() {
    assertAvailable();
    if (arguments.length > parameterCount) {
      throw new NetWasmHostError(`managed export ${name} received an invalid argument count`);
    }
    // A JavaScript import may call back into an export while managed frames are live.
    const leaveExport = enterExport();
    // As on .NET's browser runtime, an argument left out is undefined, which crosses as its parameter's default.
    let w0 = 0;
    let w1 = 0;
    let w2 = 0;
    let w3 = 0;
    let invoked = false;
    let failure;
    try {
      if (count > 0) w0 = l0(arguments[p0], handles);
      if (count > 1) w1 = l1(arguments[p1], handles);
      if (count > 2) w2 = l2(arguments[p2], handles);
      if (count > 3) w3 = l3(arguments[p3], handles);
      invoked = true;
      let value;
      try {
        const exports = instance.exports;
        switch (count) {
          case 0: value = exports[name](); break;
          case 1: value = exports[name](w0); break;
          case 2: value = exports[name](w0, w1); break;
          case 3: value = exports[name](w0, w1, w2); break;
          default: value = exports[name](w0, w1, w2, w3); break;
        }
      } catch (cause) {
        throw managedExportFailure(instance, name, cause);
      }
      return liftReturn === null ? undefined : liftReturn(value, getMemory, handles, target, targetLayout);
    } catch (cause) {
      // The failure is made here, before the handles are released, and thrown once they are.
      failure = callFailure(cause);
    } finally {
      // Strings and handle values first, in the order their handles were taken, as lowerArguments records them.
      if (transientSlots !== 0) releaseSlots(handles, transientSlots, w0, w1, w2, w3);
      // A JSObject argument's handle belongs to its managed wrapper once the call starts.
      if (!invoked && objectSlots !== 0) releaseSlots(handles, objectSlots, w0, w1, w2, w3);
      leaveExport();
    }
    throw failure;
    },
  }.managedExport);
}

// Releases the handles in the given slots; a slot whose argument was null, or never lowered, holds 0.
function releaseSlots(handles, slots, w0, w1, w2, w3) {
  if ((slots & 1) !== 0 && w0 !== 0) handles.release(w0);
  if ((slots & 2) !== 0 && w1 !== 0) handles.release(w1);
  if ((slots & 4) !== 0 && w2 !== 0) handles.release(w2);
  if ((slots & 8) !== 0 && w3 !== 0) handles.release(w3);
}

// The caller stops waiting when its signal aborts; the managed call runs on and
// is still observed to completion. Asking the export to stop is an ordinary
// call to another export.
function abandonOnAbort(signal, completion) {
  if (signal === null) return completion;
  return new Promise((resolve, reject) => {
    const abort = () => reject(signal.reason);
    signal.addEventListener("abort", abort, { once: true });
    completion.then(resolve, reject).finally(() => signal.removeEventListener("abort", abort));
  });
}

function readCallSignal(options) {
  if (options === null || typeof options !== "object" || Array.isArray(options)
      || Object.getOwnPropertySymbols(options).length !== 0) {
    throw new TypeError("managed export call options are invalid");
  }
  const descriptors = Object.getOwnPropertyDescriptors(options);
  if (Object.keys(descriptors).some(key => key !== "signal")
      || Object.values(descriptors).some(descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError("managed export call options shape is invalid");
  }
  const signal = options.signal ?? null;
  if (signal !== null && !(signal instanceof AbortSignal)) {
    throw new TypeError("managed export call signal must be an AbortSignal");
  }
  return signal;
}

export function liftResult(type, value, getMemory, handles, target, targetLayout) {
  return resultLifting(type)(value, getMemory, handles, target, targetLayout);
}

// Each ABI type's result lifting, built once; only ABI types are kept.
const resultLiftings = new Map();

function resultLifting(type) {
  let lifting = resultLiftings.get(type);
  if (lifting === undefined) {
    lifting = createResultLifting(type);
    if (isAbiType(type)) resultLiftings.set(type, lifting);
  }
  return lifting;
}

function createResultLifting(type) {
  // The managed JSObject keeps its handle; the caller only receives the object.
  if (type === "object") return (value, _getMemory, handles) => value === 0 ? null : handles.get(value);
  if (isHandleValueAbiType(type)) return (value, _getMemory, handles) => takeHandleValue(handles, value);
  // A nullable result is the address of its record, read before calling in again.
  const underlying = nullableUnderlying(type);
  if (underlying !== null) {
    return (value, getMemory, _handles, target) => {
      const memory = getMemory();
      const record = managedInteropMemoryOffset(value, target, memory);
      return new DataView(memory.buffer).getInt32(record + nullableRecord.hasValueOffset, true) === 0
        ? null
        : readScalarValue(memory, record + nullableRecord.valueOffset, underlying);
    };
  }
  if (!isTransferAbiType(type)) {
    const lift = scalarLifter(type);
    return value => lift(value);
  }
  if (type === "string") {
    return (value, getMemory, _handles, target, targetLayout) =>
      readString(value, target, targetLayout, getMemory());
  }
  const constructor = valueArrayConstructor(type);
  return (value, getMemory, _handles, target, targetLayout) =>
    readValueArray(value, target, targetLayout, getMemory(), constructor);
}

// A handle value's receiver reads it and releases the handle.
export function takeHandleValue(handles, handle) {
  if (handle === 0) return null;
  const value = handles.get(handle);
  handles.release(handle);
  return value;
}

function createLowLevelManagedExport(instance, name) {
  return (...arguments_) => {
    try {
      return instance.exports[name](...arguments_);
    } catch (cause) {
      throw managedExportFailure(instance, name, cause);
    }
  };
}

// The error a managed export's call raises: the managed exception it threw, or what the call itself threw.
function managedExportFailure(instance, name, cause) {
  const exception = instance.exports.exception_get_active();
  if (!(cause instanceof WebAssembly.Exception) || exception === 0) return cause;
  let managedType;
  try {
    managedType = instance.exports.exception_get_active_type_id();
  } finally {
    instance.exports.exception_clear_active();
  }
  return new NetWasmManagedError(name, { cause, managedType });
}

function assertExactDataObject(value, keys, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actualKeys = Object.keys(descriptors).sort();
  if (keys.some(key => !Object.hasOwn(descriptors, key))
      || actualKeys.some(key => !keys.includes(key) && !optionalRequestKeys.has(key))
      || Object.values(descriptors).some(
        descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
