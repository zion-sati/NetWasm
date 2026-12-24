// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a call into the module takes and gives back for its arguments. `host` is the running instance: its handle table
// and its exports.

// The handle of a value that crosses as one; null has none.
export function lowerHandle(host, value) {
  return value === null ? 0 : host.handles.acquire(value);
}

export function releaseHandle(host, handle) {
  if (handle !== 0) host.handles.release(handle);
}

// Frees a block the module was never given. An address is as wide as the program's pointers.
export function freeBlock(host, block) {
  if (block !== 0 && block !== 0n) host.exports.native_free(block);
}
