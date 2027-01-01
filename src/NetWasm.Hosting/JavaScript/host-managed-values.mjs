// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The managed objects and exceptions a program gave JavaScript as values. Each keeps its managed handle, which gives the
// same object back when the value returns, and which the program frees once JavaScript collected the value. Without a
// FinalizationRegistry it stays.

import { interopHandles } from "./host-interop-handles.mjs";

// A managed object JavaScript has no counterpart for.
class ManagedObject {
  toString() { return "[object ManagedObject]"; }
}

class ManagedError extends Error {
  constructor(message) {
    super(message);
    this.name = "ManagedError";
  }
}

// The instance's, made when it is first needed.
export const managedValues = host => host.managedValues ??= createManagedValues(interopHandles(host));

export function createManagedValues(handles, Registry = globalThis.FinalizationRegistry) {
  const owned = new WeakMap();
  const collected = [];
  const registry = typeof Registry === "function" ? new Registry(handle => collected.push(handle)) : undefined;
  const give = (value, handle) => {
    owned.set(value, handle);
    registry?.register(value, handle);
    return handles.acquire(value);
  };
  return {
    has: value => owned.has(value),
    handleOf: value => owned.get(value),
    giveObject: handle => give(Object.freeze(new ManagedObject()), handle),
    giveError: (message, handle) => give(new ManagedError(message), handle),
    // The managed handle of an exception that comes back, or none.
    errorHandle: value => value instanceof ManagedError ? owned.get(value) ?? 0n : 0n,
    // A value JavaScript may also end itself. `create` gets the action that does.
    giveDisposable(create, handle) {
      const value = create(() => {
        registry?.unregister(value);
        collected.push(handle);
      });
      registry?.register(value, handle, value);
      return handles.acquire(value);
    },
    // Any order frees them; taking the last costs the same however many JavaScript collected.
    takeCollected: () => collected.pop() ?? 0n,
  };
}
