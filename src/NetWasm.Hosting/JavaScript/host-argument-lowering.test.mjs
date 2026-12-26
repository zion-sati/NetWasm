// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { freeBlock, lowerHandle, releaseHandle } from "./host-argument-lowering.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";

test("a value has a handle until it is released, and null has none", () => {
  const host = { handles: createInteropHandleTable() };
  const handle = lowerHandle(host, "text");
  assert.equal(host.handles.get(handle), "text");
  assert.equal(lowerHandle(host, null), 0);
  releaseHandle(host, 0);
  assert.equal(host.handles.count, 1);
  releaseHandle(host, handle);
  assert.equal(host.handles.count, 0);
});

test("a block is freed, and none is nothing to free", () => {
  const freed = [];
  const host = { exports: { native_free: block => freed.push(block) } };
  for (const block of [0, 0n, 64, 64n]) freeBlock(host, block);
  assert.deepEqual(freed, [64, 64n]);
});
