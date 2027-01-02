// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { option, record, string, u16, u32, u64, u8 } from "./canonical-layout.mjs";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";

const sizes = layout => pointerSizes.map(bits => {
  const { align, size } = layout(bits / 8);
  return [align, size];
});

test("sizes and alignments follow the canonical ABI", () => {
  assert.deepEqual(sizes(u8), [[1, 1], [1, 1]]);
  assert.deepEqual(sizes(option(u16)), [[2, 4], [2, 4]]);
  assert.deepEqual(sizes(option(u64)), [[8, 16], [8, 16]]);
  assert.deepEqual(sizes(option(string)), [[4, 12], [8, 24]]);
  assert.deepEqual(sizes(record([["name", option(string)], ["code", option(u16)]])), [[4, 16], [8, 32]]);
  assert.deepEqual(sizes(record([["id", option(u8)], ["text", string]])), [[4, 12], [8, 24]]);
});

for (const bits of pointerSizes) {
  test(`a record is written field by field, ${bits}-bit`, () => {
    const { canonical, ...memory } = programMemory(bits);
    const address = 512;
    const { write } = record([["id", option(u8)], ["text", option(string)], ["size", u32]])(bits / 8);
    write(canonical, address, { id: 7, text: "abc", size: 0xffff_fffe });
    const view = canonical.view();
    const pointer = bits / 8;
    assert.deepEqual([view.getUint8(address), view.getUint8(address + 1), view.getUint8(address + pointer)], [1, 7, 1]);
    assert.equal(memory.string(address + pointer * 2), "abc");
    assert.equal(canonical.view().getUint32(address + pointer * 4, true), 0xffff_fffe);
    write(canonical, address, { size: 1 });
    assert.deepEqual([address, address + pointer].map(at => canonical.view().getUint8(at)), [0, 0]);
  });
}
