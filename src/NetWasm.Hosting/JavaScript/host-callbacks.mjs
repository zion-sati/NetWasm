// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The delegates that a [JSImport] of a generated host takes, which JavaScript gets as functions. `host` is the running
// instance. A delegate, even a null one, arrives as a managed handle, and `create` is the generated function's maker: it
// takes the callback, whose handle becomes 0 once it was released. A call of a null delegate throws, as in .NET.

import { writeI32 } from "./host-result-writing.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// Starts a call of a delegate. It may run while managed frames are live, as an export may, but at any depth: a sort that
// compares with it nests no deeper than the program does.
export function enterCallback(host, callback, name, given, count) {
  if (callback.handle === 0) throw new NetWasmHostError(`managed callback ${name} was called after its release`);
  host.assertDeliverable();
  if (given > count) throw new NetWasmHostError(`managed callback ${name} received an invalid argument count`);
}

// An import whose delegates belong to JavaScript: each lives until JavaScript collected its function, or ends with an
// import that failed. `callbacks` are the position and the maker of each, and `line` returns `success` or another status.
export function givingCallbacks(host, success, callbacks, line) {
  return (...values) => {
    const given = callbacks.map(([position, create]) => {
      const callback = openCallback(values[position], create);
      values[position] = callback.function;
      return callback;
    });
    const status = line(...values);
    for (const callback of given) {
      if (status === success) keepCallback(host, callback);
      else releaseCallback(host, callback);
    }
    return status;
  };
}

// An import that returns a JSSubscription, which owns the delegates: disposing of it releases them. `callbacks` are the
// handle and the maker of each, and `start` gets their functions. The program itself releases those of a failed import.
export function subscribe(host, address, callbacks, start) {
  const owned = callbacks.map(([handle, create]) => openCallback(handle, create));
  try {
    const subscription = checkSubscription(start(owned.map(callback => callback.function)));
    writeI32(host, address,
      host.handles.acquireSubscription(subscription, owned.map(callback => () => releaseCallback(host, callback))));
  } catch (error) {
    for (const callback of owned) callback.handle = 0;
    throw error;
  }
}

// An import whose promise calls one of two delegates, for its value or for its failure, unless its subscription ended
// first.
export function subscribePromise(host, address, callbacks, start) {
  const { errors } = host;
  subscribe(host, address, callbacks, ([resolve, reject]) => {
    let active = true;
    const outcome = action => value => {
      if (active) host.deliver(() => action(value));
    };
    Promise.resolve(start()).then(outcome(resolve), outcome(reason => {
      errors.captureRejection(reason);
      // An error that the delegate did not take ends with it.
      try { reject(); } finally { errors.discardPending(); }
    }));
    return { dispose() { active = false; } };
  });
}

// What releases the delegates whose functions JavaScript collected. Without a FinalizationRegistry they stay.
export function createCallbackRegistry(host, Registry = globalThis.FinalizationRegistry) {
  return typeof Registry === "function" ? new Registry(handle => host.releaseManaged(handle)) : { register() {} };
}

function openCallback(handle, create) {
  const callback = { handle, function: null };
  callback.function = Object.freeze(create(callback));
  return callback;
}

function keepCallback(host, { handle, function: given }) {
  (host.callbackRegistry ??= createCallbackRegistry(host)).register(given, handle);
}

function releaseCallback(host, callback) {
  const { handle } = callback;
  callback.handle = 0;
  host.releaseManaged(handle);
}

function checkSubscription(value) {
  if (value === null || typeof value !== "object" && typeof value !== "function" || typeof value.dispose !== "function") {
    throw new NetWasmHostError("a function that returns a JSSubscription must return an object with dispose()");
  }
  return value;
}
