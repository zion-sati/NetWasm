// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a byte stream's source may yield: a byte, an array of bytes, or a buffer of them.
export function readByteChunk(value) {
  if (value instanceof Uint8Array) return value;
  if (ArrayBuffer.isView(value)) return new Uint8Array(value.buffer, value.byteOffset, value.byteLength);
  if (value instanceof ArrayBuffer) return new Uint8Array(value);
  if (isByte(value)) return Uint8Array.of(value);
  if (Array.isArray(value) && value.every(isByte)) return Uint8Array.from(value);
  throw new TypeError("a byte stream's source must yield bytes: a number from 0 to 255, an array of them, "
    + "an ArrayBuffer or a view of one");
}

function isByte(value) {
  return Number.isInteger(value) && value >= 0 && value <= 255;
}
