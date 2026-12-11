// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError } from "./managed-errors.mjs";

const optionKeys = ["maximumHandle"];

export function createInteropHandleTable(options = { maximumHandle: 0xffff_ffff }) {
  assertExactDataObject(options, optionKeys, "interop handle table options");
  if (!Number.isInteger(options.maximumHandle)
      || options.maximumHandle < 1 || options.maximumHandle > 0xffff_ffff) {
    throw new TypeError("interop handle maximum must fit the nonzero i32 ABI space");
  }
  // Entries are kept by handle in two arrays, its value and its kind, rather than as an object in a Map: a string or
  // JSObject crossing takes and frees a handle, and the Map entry and its object made much of that cost.
  const values = [];
  const kinds = [];
  // A subscription's managed-callback releases, by handle.
  const callbackReleases = new Map();
  const released = [];
  let next = 1;
  let live = 0;
  let disposed = false;

  function allocate(value, kind) {
    if (disposed) throw new NetWasmHostError("NetWasm handle table is unavailable");
    let handle;
    if (released.length !== 0) handle = released.pop();
    else if (next > options.maximumHandle) {
      throw new NetWasmHostError("NetWasm handle table exhausted its i32 ABI space");
    } else handle = next++;
    values[handle] = value;
    kinds[handle] = kind;
    live++;
    return handle;
  }

  function isLive(handle) {
    return !disposed && handle !== 0 && handle < next && kinds[handle] !== freeEntry;
  }

  function free(handle) {
    values[handle] = undefined;
    kinds[handle] = freeEntry;
    live--;
    released.push(handle);
  }

  return Object.freeze({
    acquire(value) {
      return allocate(value, plainEntry);
    },
    // The JavaScript error a JSException holds: released when the exception is done with it, or at a later import
    // failure after the exception is collected, so at most max(16, twice the live exceptions) stay held.
    acquireHeldError(value) {
      return allocate(value, heldErrorEntry);
    },
    acquireSubscription(value, releaseManagedCallbacks) {
      const handle = allocate(value, subscriptionEntry);
      callbackReleases.set(handle, releaseManagedCallbacks);
      return handle;
    },
    get(handle) {
      const normalized = normalizeInteropHandle(handle);
      if (!isLive(normalized)) {
        throw new NetWasmHostError(`stale NetWasm handle ${normalized}`);
      }
      return values[normalized];
    },
    release(handle) {
      const normalized = normalizeInteropHandle(handle);
      if (!isLive(normalized)) {
        throw new NetWasmHostError(`stale NetWasm handle ${normalized}`);
      }
      if (kinds[normalized] === subscriptionEntry) callbackReleases.delete(normalized);
      free(normalized);
    },
    releaseSubscription(handle) {
      const normalized = normalizeInteropHandle(handle);
      if (!isLive(normalized)) return;
      const entry = takeSubscription(normalized);
      free(normalized);
      disposeSubscription(entry);
    },
    dispose() {
      for (let handle = 1; handle < next; handle++) {
        if (kinds[handle] === subscriptionEntry) {
          try { disposeSubscription(takeSubscription(handle)); } catch { }
        }
      }
      values.length = 0;
      kinds.length = 0;
      callbackReleases.clear();
      released.length = 0;
      live = 0;
      disposed = true;
    },
    get count() { return live; },
    get heldErrorCount() {
      let count = 0;
      for (let handle = 1; handle < next; handle++) if (kinds[handle] === heldErrorEntry) count++;
      return count;
    },
  });

  function takeSubscription(handle) {
    const entry = { value: values[handle], releaseManagedCallbacks: callbackReleases.get(handle) };
    callbackReleases.delete(handle);
    return entry;
  }
}

const freeEntry = 0;
const plainEntry = 1;
const heldErrorEntry = 2;
const subscriptionEntry = 3;

export function normalizeInteropHandle(handle) {
  if (!Number.isInteger(handle)) {
    throw new NetWasmHostError("NetWasm handle must be an i32");
  }
  return handle >>> 0;
}

function disposeSubscription(entry) {
  try {
    if (typeof entry.value.dispose === "function") entry.value.dispose();
  } finally {
    if (Array.isArray(entry.releaseManagedCallbacks)) {
      for (const release of entry.releaseManagedCallbacks) release();
      entry.releaseManagedCallbacks = undefined;
    }
  }
}

function assertExactDataObject(value, keys, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const prototype = Object.getPrototypeOf(value);
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actualKeys = Object.keys(descriptors).sort();
  if (prototype !== null && prototype !== Object.prototype
      || actualKeys.length !== keys.length
      || actualKeys.some((key, index) => key !== keys[index])
      || Object.values(descriptors).some(
        descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
