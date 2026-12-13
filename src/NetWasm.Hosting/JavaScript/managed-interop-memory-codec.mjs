// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { guestUnsigned } from "./guest-unsigned.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const readKeys = ["memory", "reference", "target", "targetLayout"];
const writeKeys = ["memory", "reference", "target", "targetLayout", "value"];
const offsetKeys = ["address", "memory", "target"];
// Strings are read and written in chunks of this many UTF-16 code units, within any engine's argument limit.
const stringChunk = 8192;
// Wasm memory is little-endian; a Uint16Array view uses the platform's order, which is little-endian on every
// engine NetWasm runs on. Elsewhere, or at an odd address, the code units go through a DataView one at a time.
const codeUnitsAreNative = new Uint8Array(Uint16Array.of(1).buffer)[0] === 1;

// The request forms check an object a caller built. The runtime's own calls,
// one per JSImport or JSExport call, pass the values directly: checking an
// object the runtime has just built made most of a call's cost.
export function projectManagedInteropMemoryOffset(request) {
  assertExactDataObject(request, offsetKeys, "managed interop memory-offset projection");
  return toMemoryOffset(request.address, request.target, request.memory);
}

export function managedInteropMemoryOffset(address, target, memory) {
  return toMemoryOffset(address, target, memory);
}

export function readManagedInteropString(request) {
  assertExactDataObject(request, readKeys, "managed interop string read");
  return readString(request.reference, request.target, request.targetLayout, request.memory);
}

export function readString(reference, target, targetLayout, memory) {
  if (isNullReference(reference, target)) return null;
  // The buffer is read once: each memory.buffer read is a call into the engine.
  const buffer = memoryBuffer(memory);
  const address = bufferOffset(reference, target, buffer);
  // The length is guest memory too: a reference whose header runs past the end of memory is out of range, not a
  // DataView RangeError.
  if (address + targetLayout.stringLengthOffset + 4 > buffer.byteLength) {
    throw new NetWasmHostError("managed string is outside linear memory");
  }
  const view = bufferView(buffer);
  const length = view.getInt32(address + targetLayout.stringLengthOffset, true);
  const end = address + targetLayout.stringDataOffset + length * 2;
  if (length < 0 || !Number.isSafeInteger(end) || end > buffer.byteLength) {
    throw new NetWasmHostError("managed string is outside linear memory");
  }
  const data = address + targetLayout.stringDataOffset;
  // A view over the string's UTF-16 code units, read in one call per chunk: copying them one at a time through a
  // DataView into an array made most of a short string's read.
  if (codeUnitsAreNative && data % 2 === 0) {
    const codeUnits = new Uint16Array(buffer, data, length);
    if (length <= stringChunk) return String.fromCharCode.apply(null, codeUnits);
    const chunks = [];
    for (let start = 0; start < length; start += stringChunk) {
      chunks.push(String.fromCharCode.apply(null, codeUnits.subarray(start, Math.min(start + stringChunk, length))));
    }
    return chunks.join("");
  }
  const chunks = [];
  for (let start = 0; start < length; start += stringChunk) {
    const limit = Math.min(start + stringChunk, length);
    const codeUnits = [];
    for (let index = start; index < limit; index++) {
      codeUnits.push(view.getUint16(data + index * 2, true));
    }
    chunks.push(String.fromCharCode(...codeUnits));
  }
  return chunks.join("");
}

export function writeManagedInteropString(request) {
  assertExactDataObject(request, writeKeys, "managed interop string write");
  writeString(request.value, request.reference, request.target, request.targetLayout, request.memory);
}

// The runtime's own form, one call per string a JavaScript value gives managed code: the values come straight
// from the runtime, so there is no request object to check.
export function writeString(value, reference, target, targetLayout, memory) {
  if (typeof value !== "string") {
    throw new TypeError("managed interop string value is invalid");
  }
  // The target, then the memory, then the address: the order the request form has always checked them in.
  validateTarget(target);
  const buffer = memoryBuffer(memory);
  const address = bufferOffset(reference, target, buffer);
  if (address + targetLayout.stringLengthOffset + 4 > buffer.byteLength) {
    throw new NetWasmHostError("managed string result destination is invalid");
  }
  const view = bufferView(buffer);
  const length = view.getInt32(address + targetLayout.stringLengthOffset, true);
  const data = address + targetLayout.stringDataOffset;
  const end = data + length * 2;
  if (length !== value.length || !Number.isSafeInteger(end)
      || end > buffer.byteLength) {
    throw new NetWasmHostError("managed string result destination is invalid");
  }
  if (codeUnitsAreNative && data % 2 === 0) {
    const codeUnits = new Uint16Array(buffer, data, length);
    for (let index = 0; index < length; index++) codeUnits[index] = value.charCodeAt(index);
    return;
  }
  for (let index = 0; index < length; index++) {
    view.setUint16(data + index * 2, value.charCodeAt(index), true);
  }
}

export function readValueArray(reference, target, targetLayout, memory, constructor) {
  if (typeof constructor?.BYTES_PER_ELEMENT !== "number") {
    throw new TypeError("managed interop value-array type is invalid");
  }
  if (isNullReference(reference, target)) return null;
  const { byteOffset, length } = readElementRange(
    { reference, target, targetLayout, memory }, constructor.BYTES_PER_ELEMENT);
  return new constructor(memory.buffer.slice(
    byteOffset, byteOffset + length * constructor.BYTES_PER_ELEMENT));
}

// A Span<T> argument: a typed array over the span's elements in linear memory,
// so nothing is copied and writes reach the guest. It is valid until the
// import returns or memory grows. `reference` is the span's own address.
export function readMemoryView(reference, target, targetLayout, memory, constructor) {
  if (typeof constructor?.BYTES_PER_ELEMENT !== "number") {
    throw new TypeError("managed interop memory-view type is invalid");
  }
  const address = toMemoryOffset(reference, target, memory);
  const view = memoryView(memory);
  const length = view.getInt32(address + targetLayout.spanLengthOffset, true);
  const dataAddress = target === "wasm32"
    ? view.getUint32(address + targetLayout.spanReferenceOffset, true)
    : Number(view.getBigUint64(address + targetLayout.spanReferenceOffset, true));
  if (length === 0) return new constructor(memory.buffer, 0, 0);
  const end = dataAddress + length * constructor.BYTES_PER_ELEMENT;
  if (length < 0 || !Number.isSafeInteger(end) || end > memory.buffer.byteLength) {
    throw new NetWasmHostError("managed span is outside linear memory");
  }
  if (dataAddress % constructor.BYTES_PER_ELEMENT !== 0) {
    throw new NetWasmHostError("managed span is not aligned to its element size");
  }
  return new constructor(memory.buffer, dataAddress, length);
}

function readElementRange(request, elementSize) {
  const address = toMemoryOffset(request.reference, request.target, request.memory);
  const view = memoryView(request.memory);
  const length = view.getInt32(address + request.targetLayout.arrayLengthOffset, true);
  const dataAddress = request.target === "wasm32"
    ? view.getUint32(address + request.targetLayout.arrayDataPointerOffset, true)
    : view.getBigUint64(address + request.targetLayout.arrayDataPointerOffset, true);
  const byteOffset = toMemoryOffset(dataAddress, request.target, request.memory);
  const end = byteOffset + length * elementSize;
  if (length < 0 || !Number.isSafeInteger(end) || end > request.memory.buffer.byteLength) {
    throw new NetWasmHostError("managed array is outside linear memory");
  }
  return { byteOffset, length };
}

function isNullReference(reference, target) {
  validateTarget(target);
  return target === "wasm32" ? reference === 0 : reference === 0n;
}

function toMemoryOffset(address, target, memory) {
  validateTarget(target);
  return bufferOffset(address, target, memoryBuffer(memory));
}

function memoryBuffer(memory) {
  if (!(memory instanceof WebAssembly.Memory)) {
    throw new NetWasmHostError("host service ran before NetWasm memory was available");
  }
  return memory.buffer;
}

// The target was validated first. A wasm32 guest's address is an i32, a negative one at 2 GiB and above, so anything
// but a number is not one.
function bufferOffset(address, target, buffer) {
  const value = target === "wasm32" && typeof address !== "number" ? Number.NaN : guestUnsigned(address);
  if (!Number.isSafeInteger(value) || value < 0 || value + 4 > buffer.byteLength) {
    throw new NetWasmHostError("host result descriptor is outside linear memory");
  }
  return value;
}

// A view stays valid until memory grows and replaces its buffer.
let viewedBuffer;
let cachedView;

// Also the host-service result writer's view: one cache, keyed by the buffer, serves every memory in the realm.
export function memoryView(memory) {
  return bufferView(memory.buffer);
}

function bufferView(buffer) {
  if (buffer !== viewedBuffer) {
    viewedBuffer = buffer;
    cachedView = new DataView(buffer);
  }
  return cachedView;
}

function validateTarget(target) {
  if (target !== "wasm32" && target !== "wasm64") {
    throw new TypeError("managed interop memory target is unsupported");
  }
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
