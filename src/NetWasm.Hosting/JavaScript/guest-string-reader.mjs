// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { bufferView } from "./guest-memory-view.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// Strings are read in chunks of this many UTF-16 code units, within any engine's argument limit.
const stringChunk = 8192;
// Wasm memory is little-endian; a Uint16Array view uses the platform's order, which is little-endian on every
// engine NetWasm runs on. Elsewhere, or at an odd address, the code units go through a DataView one at a time.
export const codeUnitsAreNative = new Uint8Array(Uint16Array.of(1).buffer)[0] === 1;

// The managed string at an address of a memory's buffer. Its header is guest memory too: one that runs past the end of
// memory, or gives such a length, is out of range, not a DataView RangeError.
export function stringAt(buffer, address, lengthOffset, dataOffset) {
  if (address + lengthOffset + 4 > buffer.byteLength) {
    throw new NetWasmHostError("managed string is outside linear memory");
  }
  const view = bufferView(buffer);
  const length = view.getInt32(address + lengthOffset, true);
  const data = address + dataOffset;
  const end = data + length * 2;
  if (length < 0 || !Number.isSafeInteger(end) || end > buffer.byteLength) {
    throw new NetWasmHostError("managed string is outside linear memory");
  }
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
