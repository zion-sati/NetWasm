// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { guestUnsigned } from "./guest-unsigned.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// A typed array on its way into managed code: the address of the block it is copied into, which the managed code that
// takes it frees, and its length. Null has the length -1, and an empty array has no block. An address is as wide as the
// program's pointers.
export function stageArray32(host, value) {
  return stage(host, value, 0, size => size);
}

export function stageArray64(host, value) {
  return stage(host, value, 0n, BigInt);
}

function stage(host, value, none, toSize) {
  if (value === null) return [none, -1];
  if (value.length === 0) return [none, 0];
  const block = host.exports.native_alloc(toSize(value.byteLength));
  if (block === none) throw new NetWasmHostError("the NetWasm runtime could not allocate a number array's elements");
  // The allocation may grow the memory, so its buffer is read after it.
  new Uint8Array(host.memory.buffer, guestUnsigned(block), value.byteLength)
    .set(new Uint8Array(value.buffer, value.byteOffset, value.byteLength));
  return [block, value.length];
}
