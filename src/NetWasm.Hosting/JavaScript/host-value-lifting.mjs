// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a generated host calls to give JavaScript a managed value that is not a scalar. `host` is the running instance:
// its memory and its handle table.

import { bufferView } from "./guest-memory-view.mjs";
import { stringAt } from "./guest-string-reader.mjs";
import { interopHandles } from "./host-interop-handles.mjs";
import { nullableValueOffset } from "./host-nullable-record.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

export function liftString(host, address, lengthOffset, dataOffset) {
  // The buffer is read once: each memory.buffer read is a call into the engine.
  return address === 0 ? null : stringAt(host.memory.buffer, address, lengthOffset, dataOffset);
}

export function liftObject(host, handle) {
  return handle === 0 ? null : interopHandles(host).get(handle);
}

// The value a handle stands for, which the program gives up.
export function takeHandle(host, handle) {
  const value = liftObject(host, handle);
  if (handle !== 0) interopHandles(host).release(handle);
  return value;
}

// A nullable's record holds whether it has a value, then the value, which `read` takes at its own width.
export function liftNullable(host, address, read) {
  const view = bufferView(host.memory.buffer);
  return view.getInt32(address, true) === 0 ? null : read(view, address + nullableValueOffset);
}

// A number array is copied out of memory. Its elements' address is as wide as the program's pointers.
export function liftArray32(host, address, lengthOffset, dataPointerOffset, constructor) {
  return address === 0 ? null : arrayAt(host, address + lengthOffset, address + dataPointerOffset, pointer32, constructor);
}

export function liftArray64(host, address, lengthOffset, dataPointerOffset, constructor) {
  return address === 0 ? null : arrayAt(host, address + lengthOffset, address + dataPointerOffset, pointer64, constructor);
}

function arrayAt(host, lengthAddress, pointerAddress, pointer, constructor) {
  const { data, end } = elementsAt(host, lengthAddress, pointerAddress, pointer, constructor, "array");
  return new constructor(host.memory.buffer.slice(data, end));
}

// A span is a typed array over its elements, so writes reach the program. It holds until the import returns or the memory
// grows.
export function liftView32(host, address, lengthOffset, dataPointerOffset, constructor) {
  return viewAt(host, address + lengthOffset, address + dataPointerOffset, pointer32, constructor);
}

export function liftView64(host, address, lengthOffset, dataPointerOffset, constructor) {
  return viewAt(host, address + lengthOffset, address + dataPointerOffset, pointer64, constructor);
}

function viewAt(host, lengthAddress, pointerAddress, pointer, constructor) {
  const { data, length } = elementsAt(host, lengthAddress, pointerAddress, pointer, constructor, "span");
  // An empty span's address may be anything.
  if (length === 0) return new constructor(host.memory.buffer, 0, 0);
  if (data % constructor.BYTES_PER_ELEMENT !== 0) {
    throw new NetWasmHostError("managed span is not aligned to its element size");
  }
  return new constructor(host.memory.buffer, data, length);
}

const pointer32 = (view, address) => view.getUint32(address, true);
const pointer64 = (view, address) => Number(view.getBigUint64(address, true));

function elementsAt(host, lengthAddress, pointerAddress, pointer, constructor, kind) {
  const { buffer } = host.memory;
  const view = bufferView(buffer);
  const length = view.getInt32(lengthAddress, true);
  const data = pointer(view, pointerAddress);
  const end = data + length * constructor.BYTES_PER_ELEMENT;
  if (length < 0 || length > 0 && (!Number.isSafeInteger(end) || end > buffer.byteLength)) {
    throw new NetWasmHostError(`managed ${kind} is outside linear memory`);
  }
  return { data, end, length };
}
