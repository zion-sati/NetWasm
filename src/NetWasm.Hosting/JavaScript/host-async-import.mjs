// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An asynchronous [JSImport] in a generated host: the promise's outcome goes to the import's resolve or reject export,
// unless the session closed first, which canceled the managed task. `host.deliver` runs an action that enters the module
// from outside: it keeps what the action throws as the session's failure, then runs the program's event loop.

import { lowerHandle, releaseHandle } from "./host-argument-lowering.mjs";
import { stageArray32, stageArray64 } from "./host-array-staging.mjs";
import { checkObject } from "./host-value-checking.mjs";

// `names` are the import's three completion exports. `settle` converts the value, then gives it to the resolve export.
export function startAsyncImport(host, task, promise, names, settle) {
  const { errors, pendingImports } = host;
  const outcome = action => value => {
    if (pendingImports.delete(task)) host.deliver(() => action(value));
  };
  const reject = () => host.exports[names.reject](task);
  pendingImports.set(task, () => host.exports[names.cancel](task));
  Promise.resolve(promise).then(
    outcome(value => {
      let deliver;
      // A value the task's result cannot take fails the task with the conversion's error.
      try { deliver = settle(host, value); } catch (cause) {
        errors.captureThrow(cause);
        reject();
        return;
      }
      deliver(host.exports[names.resolve], task);
    }),
    outcome(reason => {
      errors.captureRejection(reason);
      reject();
    }));
}

export const settleVoid = () => (resolve, task) => resolve(task);

// A type whose value crosses as one Wasm value, converted by its own function.
export const settleScalar = lower => (_host, value) => {
  const lowered = lower(value);
  return (resolve, task) => resolve(task, lowered);
};

// A nullable crosses as two Wasm values: whether it has one, and the value.
export const settleNullable = lower => (_host, value) => {
  const lowered = lower(value);
  return (resolve, task) => resolve(task, value === null || value === undefined ? 0 : 1, lowered);
};

// The resolve export reads the value before it returns, so its handle ends here.
export const settleHandle = check => (host, value) => {
  const handle = lowerHandle(host, check(value));
  return (resolve, task) => {
    try { resolve(task, handle); } finally { releaseHandle(host, handle); }
  };
};

// The managed wrapper of an object owns the handle once the resolve export returned.
export function settleObject(host, value) {
  const handle = lowerHandle(host, checkObject(value));
  return (resolve, task) => {
    try { resolve(task, handle); } catch (cause) {
      releaseHandle(host, handle);
      throw cause;
    }
  };
}

export const settleArray32 = (convert, constructor) => (host, value) =>
  settleBlock(stageArray32(host, convert(value, constructor)));

export const settleArray64 = (convert, constructor) => (host, value) =>
  settleBlock(stageArray64(host, convert(value, constructor)));

// The resolve export builds the array from the block and frees it.
const settleBlock = ([block, length]) => (resolve, task) => resolve(task, block, length);
