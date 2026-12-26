// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { readByteChunk } from "./byte-chunk.mjs";

test("a chunk of a byte stream is a byte, an array of bytes or a buffer of them", () => {
  const { buffer } = Uint8Array.of(0, 1, 2, 3);
  for (const chunk of [Uint8Array.of(1, 2), new DataView(buffer, 1, 2), Uint8Array.of(1, 2).buffer, [1, 2]]) {
    assert.deepEqual(readByteChunk(chunk), Uint8Array.of(1, 2));
  }
  assert.deepEqual(readByteChunk(255), Uint8Array.of(255));
  for (const chunk of [256, -1, 0.5, [1, 256], "a", null, undefined, {}]) {
    assert.throws(() => readByteChunk(chunk), { name: "TypeError", message: /^a byte stream's source must yield bytes/ });
  }
});
