// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import {
  describeValueArray,
  isHandleValueAbiType,
  isHostObject,
  isMemoryViewAbiType,
  isScalarAbiType,
  isValueArrayAbiType,
  memoryViewConstructor,
  nullableRecord,
  nullableUnderlying,
  requireHandleValue,
  toValueArray,
  valueArrayConstructor,
} from "./interop-abi-types.mjs";
import { takeHandleValue } from "./managed-interop-export.mjs";
import { normalizeInteropHandle } from "./interop-handle-table.mjs";
import {
  lowerScalar,
  scalarLifter,
  scalarLowerer,
  writeScalarResult,
} from "./interop-scalar-codec.mjs";
import {
  createManagedInteropCallback,
  releaseManagedInteropCallback,
} from "./managed-interop-callback.mjs";
import {
  managedInteropMemoryOffset,
  memoryView,
  readMemoryView,
  readString,
  readValueArray,
} from "./managed-interop-memory-codec.mjs";
import { isEngineCrash } from "./engine-crash.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { createManagedCallbackLifetime } from "./managed-callback-lifetime.mjs";

// Where a staged number array result's length follows its block's address (the compiler's
// ByteArrayJavaScriptImportResultMarshaller.LengthOffset).
const stagedLengthOffset = 8;

const requestKeys = [
  "assertAsyncDeliveryAvailable",
  "callbacks",
  "descriptor",
  "errors",
  "exceptionReporter",
  "getInstance",
  "getMemory",
  "handles",
  "isClosed",
  "observeAsyncFailure",
  "pendingAsyncOperations",
  "service",
  "staging",
  "statusAbi",
  "target",
  "targetLayout",
];

export function createInteropStatusService(
  request, observeAsyncCompletion = () => {}, isImportActive = () => false) {
  assertExactDataObject(request, requestKeys, "interop status-service request");
  if (typeof request.service !== "function" || typeof request.getMemory !== "function"
      || typeof request.getInstance !== "function" || typeof request.isClosed !== "function"
      || typeof request.assertAsyncDeliveryAvailable !== "function"
      || typeof request.observeAsyncFailure !== "function"
      || typeof observeAsyncCompletion !== "function" || typeof isImportActive !== "function") {
    throw new TypeError("interop status-service actions are invalid");
  }
  if (request.errors === null || typeof request.errors !== "object"
      || typeof request.errors.captureThrow !== "function"
      || typeof request.errors.captureRejection !== "function"
      || typeof request.errors.discardPending !== "function") {
    throw new TypeError("interop status-service error channel is invalid");
  }
  if (!(request.pendingAsyncOperations instanceof Map)) {
    throw new TypeError("interop status-service pending-operation registry is invalid");
  }
  if (request.staging === null || typeof request.staging !== "object"
      || typeof request.staging.stage !== "function" || typeof request.staging.discard !== "function") {
    throw new TypeError("interop status-service number-array staging is invalid");
  }

  // The signature is read once: a descriptor changed after this point changes nothing, and each parameter's
  // lifting and the result's writing are chosen here rather than on every call.
  if (request.descriptor === null || typeof request.descriptor !== "object"
      || !Array.isArray(request.descriptor.parameters)) {
    throw new TypeError("interop status-service descriptor is invalid");
  }
  const descriptor = Object.freeze({
    ...request.descriptor, parameters: Object.freeze([...request.descriptor.parameters]),
  });
  const { parameters } = descriptor;
  // A nullable argument arrives as two Wasm values, its presence and its value; any other as one.
  const nullables = parameters.map(nullableUnderlying);
  const lifters = parameters.map(
    (type, index) => type === "callback" ? null : createArgumentLifter(request, type, nullables[index]));
  const writeResult = createResultWriter(request, descriptor.result);
  const hasCallbacks = parameters.includes("callback");
  if (descriptor.asyncReturn == null && descriptor.result !== "promise" && !hasCallbacks) {
    const direct = createDirectImport(request, lifters, nullables, writeResult);
    if (direct !== null) return direct;
  }
  // A subscription or Promise-style result owns its callbacks; any other import's callbacks belong to JavaScript.
  const lifetime = descriptor.result !== "subscription" && descriptor.result !== "promise" && hasCallbacks
    ? createManagedCallbackLifetime(
      handle => releaseManagedInteropCallback({ getInstance: request.getInstance, handle }), request.isClosed)
    : null;
  return Object.freeze((...argumentsWithDescriptor) => {
    const descriptorAddress = argumentsWithDescriptor.pop();
    const adopted = [];
    let owned = [];
    try {
      const asyncHandle = descriptor.asyncReturn == null
        ? 0
        : normalizeInteropHandle(argumentsWithDescriptor.pop());
      if (lifetime !== null) owned = ownedCallbackHandles(parameters, nullables, argumentsWithDescriptor);
      const callbackHandles = [];
      const argumentsForService = [];
      for (let index = 0, position = 0; index < parameters.length; index++) {
        if (nullables[index] !== null) {
          argumentsForService.push(
            lifters[index](argumentsWithDescriptor[position], argumentsWithDescriptor[position + 1]));
          position += 2;
          continue;
        }
        if (lifters[index] !== null) {
          argumentsForService.push(lifters[index](argumentsWithDescriptor[position++]));
          continue;
        }
        const argument = liftCallback(request, descriptor, argumentsWithDescriptor[position++], index,
          callbackHandles, observeAsyncCompletion, isImportActive);
        if (lifetime !== null && argument !== null) {
          const callback = lifetime.adopt(callbackHandles.at(-1), argument);
          adopted.push(callback);
          argumentsForService.push(callback.function);
          continue;
        }
        argumentsForService.push(argument);
      }
      let result;
      if (descriptor.asyncReturn != null) {
        const status = startAsyncOperation(
          request, descriptor, asyncHandle, argumentsForService, observeAsyncCompletion);
        for (const callback of adopted) callback.keep();
        return status;
      }
      if (descriptor.result === "promise") {
        const promiseCallbacks = argumentsForService.filter((_, index) => parameters[index] === "callback");
        if (promiseCallbacks.length !== 2) {
          throw new NetWasmHostError(
            "a Promise host service requires success and failure callbacks");
        }
        let active = true;
        Promise.resolve(request.service(...argumentsForService.filter(
          (_, index) => parameters[index] !== "callback"))).then(
          value => {
            if (active) settleAsyncCompletion(request, () => promiseCallbacks[0](value), observeAsyncCompletion);
          },
          reason => {
            if (active) {
              settleAsyncCompletion(request, () => {
                request.errors.captureRejection(reason);
                // A failure callback that raises no JSException leaves the error untaken; it ends with the callback.
                try { promiseCallbacks[1](); } finally { request.errors.discardPending(); }
              }, observeAsyncCompletion);
            }
          });
        result = { dispose() { active = false; } };
      } else {
        result = request.service(...argumentsForService);
      }
      writeResult(result, descriptorAddress, callbackHandles);
      for (const callback of adopted) callback.keep();
      return request.statusAbi.successStatus;
    } catch (cause) {
      // The JSException managed code raises for the failure carries what the import threw.
      request.errors.captureThrow(cause);
      // The failed import's callbacks end with it.
      for (const callback of adopted) callback.drop();
      for (const handle of owned) lifetime.release(handle);
      return request.statusAbi.hostFailureStatus;
    }
  });
}

// The most parameters an import takes on the direct path; one that takes more is called as any other.
const directParameterLimit = 4;
const noCallbackHandles = Object.freeze([]);

// An import with no callback, no asynchronous or Promise-style result and at most four parameters. Each argument is
// lifted into a local from the call's own arguments and the service is called with them, so a call allocates nothing
// the service does not take. Everything a call keeps is in its own frame, so an import re-entered through an export
// it calls shares nothing with the call outside it.
function createDirectImport(request, lifters, nullables, writeResult) {
  const count = lifters.length;
  if (count > directParameterLimit) return null;
  // Where each parameter's first Wasm value is, and whether a second follows it.
  const positions = [];
  for (let index = 0, position = 0; index < directParameterLimit; index++) {
    positions.push(position);
    position += index < count && nullables[index] !== null ? 2 : 1;
  }
  const [p0, p1, p2, p3] = positions;
  const [l0, l1, l2, l3] = [...lifters, null, null, null, null];
  // A method, as the arrow functions it stands for: it cannot be constructed and has no prototype.
  return Object.freeze({
    interopImport() {
    // The result descriptor's address is the last Wasm value. A value the call did not pass, before it, is undefined.
    const values = arguments.length - 1;
    const descriptorAddress = arguments[values];
    try {
      // Every argument is lifted, in order, before the service is read and called.
      const a0 = count > 0
        ? l0(p0 < values ? arguments[p0] : undefined, p0 + 1 < values ? arguments[p0 + 1] : undefined) : undefined;
      const a1 = count > 1
        ? l1(p1 < values ? arguments[p1] : undefined, p1 + 1 < values ? arguments[p1 + 1] : undefined) : undefined;
      const a2 = count > 2
        ? l2(p2 < values ? arguments[p2] : undefined, p2 + 1 < values ? arguments[p2 + 1] : undefined) : undefined;
      const a3 = count > 3
        ? l3(p3 < values ? arguments[p3] : undefined, p3 + 1 < values ? arguments[p3 + 1] : undefined) : undefined;
      let result;
      switch (count) {
        case 0: result = request.service(); break;
        case 1: result = request.service(a0); break;
        case 2: result = request.service(a0, a1); break;
        case 3: result = request.service(a0, a1, a2); break;
        default: result = request.service(a0, a1, a2, a3); break;
      }
      writeResult(result, descriptorAddress, noCallbackHandles);
      return request.statusAbi.successStatus;
    } catch (cause) {
      // The JSException managed code raises for the failure carries what the import threw.
      request.errors.captureThrow(cause);
      return request.statusAbi.hostFailureStatus;
    }
    },
  }.interopImport);
}

// The handles of the callbacks an import passes, read before any argument can fail: a nullable argument arrives as two
// Wasm values, and a null delegate as handle 0.
function ownedCallbackHandles(parameters, nullables, values) {
  const handles = [];
  for (let index = 0, position = 0; index < parameters.length; index++) {
    if (parameters[index] === "callback") {
      const handle = normalizeInteropHandle(values[position]);
      if (handle !== 0) handles.push(handle);
    }
    position += nullables[index] === null ? 1 : 2;
  }
  return handles;
}

// A parameter's lifting from its Wasm values, chosen once for the import: its value, or a nullable's presence and
// value. Any type not named here is a scalar's, or fails as liftScalar does when a value is lifted as one.
function createArgumentLifter(request, type, underlying) {
  if (underlying !== null) {
    const lift = scalarLifter(underlying);
    return (present, value) => present !== 0 ? lift(value) : null;
  }
  if (type === "string") {
    return value => readString(value, request.target, request.targetLayout, request.getMemory());
  }
  if (isValueArrayAbiType(type)) {
    const constructor = valueArrayConstructor(type);
    return value => readValueArray(value, request.target, request.targetLayout, request.getMemory(), constructor);
  }
  if (isMemoryViewAbiType(type)) {
    const constructor = memoryViewConstructor(type);
    return value => readMemoryView(value, request.target, request.targetLayout, request.getMemory(), constructor);
  }
  if (type === "object" || type === "subscription") {
    return value => value === 0 ? null : request.handles.get(value);
  }
  if (isHandleValueAbiType(type)) return value => takeHandleValue(request.handles, value);
  const lift = scalarLifter(type);
  return value => lift(value);
}

function liftCallback(
  request, descriptor, value, index, callbackHandles, observeAsyncCompletion, isImportActive) {
  const handle = normalizeInteropHandle(value);
  callbackHandles.push(handle);
  const callback = createManagedInteropCallback({
    callbacks: request.callbacks,
    descriptor,
    exceptionReporter: request.exceptionReporter,
    getInstance: request.getInstance,
    getMemory: request.getMemory,
    handle,
    handles: request.handles,
    parameterIndex: index,
    staging: request.staging,
    target: request.target,
    targetLayout: request.targetLayout,
  });
  // Promise callbacks already notify through settleAsyncCompletion. Ordinary
  // callbacks can also complete work the program awaits, which its event loop
  // then runs. Observe only
  // after the callback releases its transient handles and the outer Wasm
  // stack has returned, including synchronous guest-to-host reentrancy.
  if (callback === null || descriptor.result === "promise") return callback;
  return Object.freeze((...arguments_) => {
    const external = !isImportActive();
    let failure;
    let result;
    try {
      if (external) request.assertAsyncDeliveryAvailable();
      result = callback(...arguments_);
    } catch (cause) {
      // Reentrant failures return through the active import's status ABI.
      // Managed code may recover; only external delivery can fail the host
      // observation independently of the managed process status.
      if (external) failure = cause === undefined ? Object.freeze({}) : cause;
      // No managed code can recover the module from the engine stopping it.
      else if (isEngineCrash(cause)) request.observeAsyncFailure(cause);
      throw cause;
    } finally {
      queueMicrotask(() => {
        try { observeAsyncCompletion(failure); } catch { }
      });
    }
    return result;
  });
}

function startAsyncOperation(request, descriptor, asyncHandle, argumentsForService, observeAsyncCompletion) {
  const instance = request.getInstance();
  const resolve = instance?.exports?.[descriptor.resolveExport];
  const reject = instance?.exports?.[descriptor.rejectExport];
  const cancel = instance?.exports?.[descriptor.cancelExport];
  if (typeof resolve !== "function" || typeof reject !== "function"
      || typeof cancel !== "function") {
    throw new NetWasmHostError(
      `managed async completion for ${descriptor.module}.${descriptor.name} is unavailable`);
  }
  const operation = {
    active: true,
    cancel() {
      if (!operation.active) return;
      operation.active = false;
      request.pendingAsyncOperations.delete(asyncHandle);
      cancel(asyncHandle);
    },
  };
  request.pendingAsyncOperations.set(asyncHandle, operation);
  let promise;
  try {
    promise = Promise.resolve(request.service(...argumentsForService));
  } catch (cause) {
    operation.active = false;
    request.pendingAsyncOperations.delete(asyncHandle);
    throw cause;
  }
  promise.then(
    value => {
      if (!operation.active) return;
      operation.active = false;
      request.pendingAsyncOperations.delete(asyncHandle);
      let resolution;
      try {
        resolution = prepareAsyncResolution(request, descriptor.result, asyncHandle, resolve, value);
      } catch (cause) {
        // A value the task's result cannot take fails the task with the conversion's error.
        settleAsyncCompletion(request, () => {
          request.errors.captureThrow(cause);
          reject(asyncHandle);
        }, observeAsyncCompletion);
        return;
      }
      settleAsyncCompletion(request, resolution, observeAsyncCompletion);
    },
    reason => {
      if (!operation.active) return;
      operation.active = false;
      request.pendingAsyncOperations.delete(asyncHandle);
      // The task's JSException carries the reason the promise rejected with.
      settleAsyncCompletion(request, () => {
        request.errors.captureRejection(reason);
        reject(asyncHandle);
      }, observeAsyncCompletion);
    });
  return request.statusAbi.successStatus;
}

function prepareAsyncResolution(request, result, asyncHandle, resolve, value) {
  const { handles } = request;
  if (result === "void") return () => resolve(asyncHandle);
  if (isScalarAbiType(result)) {
    const normalized = lowerScalar(result, value);
    return () => resolve(asyncHandle, normalized);
  }
  const underlying = nullableUnderlying(result);
  if (underlying !== null) {
    const present = value !== null && value !== undefined;
    const normalized = lowerScalar(underlying, present ? value : null);
    return () => resolve(asyncHandle, present ? 1 : 0, normalized);
  }
  if (isValueArrayAbiType(result)) {
    // The resolve export builds the array from the staged block and frees it.
    const [address, length] = request.staging.stage(result, transferResult(result, value));
    return () => resolve(asyncHandle, address, length);
  }
  const normalized = transferResult(result, value);
  // The resolve export copies a string before returning, so its handle ends here.
  // A JSObject wrapper owns its handle once resolve succeeds.
  return () => {
    const handle = normalized === null || normalized === undefined ? 0 : handles.acquire(normalized);
    let transferred = false;
    try {
      resolve(asyncHandle, handle);
      transferred = result === "object";
    } finally {
      if (handle !== 0 && !transferred) handles.release(handle);
    }
  };
}

// The value a string, JSObject or array result crosses as, as .NET's browser runtime reads it: undefined is null,
// and a plain array of numbers is copied into its typed array.
function transferResult(type, result) {
  if (isHandleValueAbiType(type)) {
    requireHandleValue(type, result);
    return result;
  }
  if (result === null || result === undefined) return null;
  if (type === "string" && typeof result !== "string") {
    throw new NetWasmHostError("a string host service must return string or null");
  }
  if (isValueArrayAbiType(type)) {
    const array = toValueArray(type, result);
    if (array === null) {
      throw new NetWasmHostError(type === "bytes"
        ? "a byte-array host service must return Uint8Array, an array, or null"
        : `a host service result: ${describeValueArray(type)}`);
    }
    return array;
  }
  if (type === "object" && !isHostObject(result)) {
    throw new NetWasmHostError(
      "a JSObject host service must return an object, function, or null");
  }
  return result;
}

function settleAsyncCompletion(request, action, observeAsyncCompletion) {
  let failure;
  try {
    request.assertAsyncDeliveryAvailable();
    action();
  } catch (cause) {
    failure = cause === undefined ? Object.freeze({}) : cause;
    try {
      request.observeAsyncFailure(cause);
    } catch {
      // A failure observer is terminal notification plumbing. The original
      // completion failure is already contained and must not escape again.
    }
  }
  try { observeAsyncCompletion(failure); } catch {
    // Observation must not reject the already-settled service Promise.
  }
}

// How a result of this type is written to the result descriptor, chosen once for the import. Every writer but void's
// first finds the descriptor's slot in memory, so a slot outside memory fails before any handle is taken.
function createResultWriter(request, type) {
  if (type === "void") return () => {};
  const resultSlot = (memory, descriptorAddress) =>
    managedInteropMemoryOffset(descriptorAddress, request.target, memory) + request.statusAbi.scalarResultOffset;
  if (isScalarAbiType(type)) {
    const lower = scalarLowerer(type);
    return (result, descriptorAddress) => {
      const memory = request.getMemory();
      const byteOffset = resultSlot(memory, descriptorAddress);
      writeScalarResult(memory, byteOffset, type, lower(result));
    };
  }
  const underlying = nullableUnderlying(type);
  if (underlying !== null) {
    const lower = scalarLowerer(underlying);
    return (result, descriptorAddress) => {
      const memory = request.getMemory();
      const byteOffset = resultSlot(memory, descriptorAddress);
      const present = result !== null && result !== undefined;
      new DataView(memory.buffer).setInt32(byteOffset + nullableRecord.hasValueOffset, present ? 1 : 0, true);
      if (present) writeScalarResult(memory, byteOffset + nullableRecord.valueOffset, underlying, lower(result));
    };
  }
  // Managed code converts a handle value and releases its handle.
  if (isHandleValueAbiType(type)) {
    return (result, descriptorAddress) => {
      const memory = request.getMemory();
      const byteOffset = resultSlot(memory, descriptorAddress);
      requireHandleValue(type, result);
      const { handles } = request;
      writeHandle(result === null || result === undefined ? 0 : handles.acquire(result), memory, byteOffset);
    };
  }
  if (isValueArrayAbiType(type)) {
    // The managed side reads the staged block's address, then the length 8 bytes after it, and frees the block.
    return (result, descriptorAddress) => {
      const byteOffset = resultSlot(request.getMemory(), descriptorAddress);
      const [address, length] = request.staging.stage(type, transferResult(type, result));
      const view = new DataView(request.getMemory().buffer);
      if (request.target === "wasm64") view.setBigUint64(byteOffset, address, true);
      else view.setUint32(byteOffset, address, true);
      view.setInt32(byteOffset + stagedLengthOffset, length, true);
    };
  }
  if (type === "string" || type === "object") {
    return (result, descriptorAddress) => {
      const memory = request.getMemory();
      const byteOffset = resultSlot(memory, descriptorAddress);
      const transferred = transferResult(type, result);
      writeHandle(transferred === null ? 0 : request.handles.acquire(transferred), memory, byteOffset);
    };
  }
  if (type === "subscription" || type === "promise") {
    return (result, descriptorAddress, callbackHandles) => {
      const memory = request.getMemory();
      const byteOffset = resultSlot(memory, descriptorAddress);
      if (!isHostObject(result) || typeof result.dispose !== "function") {
        throw new NetWasmHostError(
          "a subscription host service must return an object with dispose()");
      }
      const releaseManagedCallbacks = callbackHandles.map(handle => () =>
        releaseManagedInteropCallback({ getInstance: request.getInstance, handle }));
      writeHandle(request.handles.acquireSubscription(result, releaseManagedCallbacks), memory, byteOffset);
    };
  }
  return (_result, descriptorAddress) => {
    resultSlot(request.getMemory(), descriptorAddress);
    throw new NetWasmHostError(`unsupported host-service result ${type}`);
  };
}

// The codec's view, one per memory buffer and replaced when memory grows: a result written on every import call
// should not allocate a view to do it. The slot was checked to lie in memory before any handle was taken.
function writeHandle(handle, memory, byteOffset) {
  memoryView(memory).setInt32(byteOffset, handle, true);
}


function assertExactDataObject(value, keys, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actualKeys = Object.keys(descriptors).sort();
  if (actualKeys.length !== keys.length
      || actualKeys.some((key, index) => key !== keys[index])
      || Object.values(descriptors).some(
        descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
