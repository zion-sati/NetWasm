// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a generated host calls to write an import's result where the managed caller reads it. `host` is the running
// instance: its memory, its handle table and its exports. The value is an argument, so it is complete before the memory
// is read, which the JavaScript function may have grown.

import { bufferView } from "./guest-memory-view.mjs";
import { lowerHandle } from "./host-argument-lowering.mjs";
import { stageArray32, stageArray64 } from "./host-array-staging.mjs";
import { nullableValueOffset } from "./host-nullable-record.mjs";

// Where a staged number array's length follows its block's address (the compiler's
// ByteArrayJavaScriptImportResultMarshaller.LengthOffset).
const stagedLengthOffset = 8;

export function writeI32(host, address, value) {
  bufferView(host.memory.buffer).setInt32(address, value, true);
}

export function writeI64(host, address, value) {
  bufferView(host.memory.buffer).setBigInt64(address, value, true);
}

export function writeF32(host, address, value) {
  bufferView(host.memory.buffer).setFloat32(address, value, true);
}

export function writeF64(host, address, value) {
  bufferView(host.memory.buffer).setFloat64(address, value, true);
}

// A value that crosses as a handle, which the managed side releases.
export function writeHandle(host, address, value) {
  writeI32(host, address, lowerHandle(host, value));
}

export function writeArray32(host, address, value) {
  const [block, length] = stageArray32(host, value);
  writeI32(host, address, block);
  writeI32(host, address + stagedLengthOffset, length);
}

export function writeArray64(host, address, value) {
  const [block, length] = stageArray64(host, value);
  writeI64(host, address, block);
  writeI32(host, address + stagedLengthOffset, length);
}

// A nullable's record: whether it has a value, then the value.
export function writeNullable(host, address, value, write, lower) {
  const present = value !== null && value !== undefined;
  writeI32(host, address, present ? 1 : 0);
  if (present) write(host, address + nullableValueOffset, lower(value));
}
