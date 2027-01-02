// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How managed code reads and makes the JavaScript values it holds by handle: those of object, exception, array and
// memory view arguments and results. A handle 0 is null, and the receiver of a handle releases it. Each function takes
// the running instance and gives the one the program imports, so a host carries only those its program calls.

import { lowerHandle, releaseHandle } from "./host-argument-lowering.mjs";
import { managedValues } from "./host-managed-values.mjs";
import { liftObject } from "./host-value-lifting.mjs";
import { ManagedMemoryView } from "./managed-memory-view.mjs";

// The numbering is CoreLib's JSValueKind.
export const valueKind = host => handle => {
  const value = liftObject(host, handle);
  if (value === null || value === undefined) return 0;
  const primitive = primitiveKinds[typeof value];
  if (primitive !== undefined) return primitive;
  if (managedValues(host).has(value)) return value instanceof Error ? 9 : 8;
  if (Array.isArray(value)) return 7;
  return objectKinds.find(([type]) => value instanceof type)?.[1] ?? 13;
};

const primitiveKinds = { boolean: 1, number: 2, bigint: 3, string: 4 };
const objectKinds = [[Date, 5], [Error, 6], [Uint8Array, 10], [Int32Array, 11], [Float64Array, 12]];

export const valueNumber = host => handle => {
  const value = liftObject(host, handle);
  return value instanceof Date ? value.getTime() : Number(value);
};

export const valueBigInt = host => handle => BigInt.asIntN(64, liftObject(host, handle));

export const valueString = host => handle => String(liftObject(host, handle));

// An exception's message, as .NET's browser runtime reads a JavaScript value crossing as one: its toString(), so an Error
// reads as "Name: message".
export const valueMessage = host => handle => String(liftObject(host, handle).toString());

// The value itself, which the import's result type converts.
export const readValue = host => handle => liftObject(host, handle);

export const valueLength = host => handle => liftObject(host, handle).length;

export const valueElement = host => (handle, index) => acquire(host, liftObject(host, handle)[index]);

export const valueManaged = host => handle => managedValues(host).handleOf(liftObject(host, handle));

// A handle for a value the program gives, which the import's parameter type converted.
export const makeValue = host => value => acquire(host, value);

// Another handle for a value the program holds.
export const copyValue = host => handle => handle === 0 ? 0 : host.handles.acquire(host.handles.get(handle));

export const releaseValue = host => handle => releaseHandle(host, handle);

export const makeDate = host => milliseconds => host.handles.acquire(new Date(milliseconds));

export const makeArray = host => length => host.handles.acquire(new Array(length).fill(null));

export const setValueElement = host => (array, index, element) => {
  liftObject(host, array)[index] = liftObject(host, element);
  releaseHandle(host, element);
};

export const makeManagedObject = host => handle => managedValues(host).giveObject(handle);

export const makeManagedError = host => (message, handle) => managedValues(host).giveError(message, handle);

// .NET's IMemoryView over an ArraySegment C# passed: the array's managed handle ends when JavaScript disposes or collects
// the view.
export const makeMemoryView = host => (handle, address, length, kind) => managedValues(host).giveDisposable(
  release => new ManagedMemoryView(() => host.memory, address, length, kind, release), handle);

export const takeCollected = host => () => managedValues(host).takeCollected();

const acquire = (host, value) => lowerHandle(host, value ?? null);
