// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";

test("strings and bytes are allocated for the program, and empty ones are not", () => {
  for (const bits of pointerSizes) {
    const { allocations, canonical, pair, string } = programMemory(bits);
    canonical.writeString(0, "h\u00e9");
    canonical.writeString(16, "");
    assert.equal(string(0), "h\u00e9");
    assert.deepEqual(pair(16), [0, 0]);
    assert.deepEqual(allocations, [[1, 3]]);
  }
});

test("a list is its items in one block", () => {
  for (const bits of pointerSizes) {
    const { allocations, canonical, pair } = programMemory(bits);
    canonical.writeList(0, [7, 9], 4, (address, item) => canonical.view().setInt32(address, item, true));
    canonical.writeList(16, [], 4, () => { throw new Error("no items"); });
    const [address, count] = pair(0);
    assert.equal(count, 2);
    assert.deepEqual([canonical.view().getInt32(address, true), canonical.view().getInt32(address + 4, true)], [7, 9]);
    assert.deepEqual(pair(16), [0, 0]);
    assert.deepEqual(allocations, [[bits / 8, 8]]);
  }
});

test("an address is unsigned", () => {
  assert.equal(programMemory(32).canonical.toNumber(-0x8000_0000), 0x8000_0000);
  assert.equal(programMemory(64).canonical.toNumber(0x1_0000_0000n), 0x1_0000_0000);
});
