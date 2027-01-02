// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { createProgramOutput } from "./host-wasi-output.mjs";

const written = bytes => new TextDecoder().decode(bytes);

test("a write completes at once and its bytes arrive after the program returned, in order", async () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    const seen = [];
    const output = createProgramOutput(canonical, bytes => seen.push(written(bytes)));
    const ends = output.open();
    assert.notEqual(Number(ends & 0xffff_ffffn), Number(ends >> 32n));
    const future = output.start(Number(ends & 0xffff_ffffn));
    canonical.bytes(64, 5).set(new TextEncoder().encode("hello"));
    assert.equal(output.write(2, core(64), core(5)), 5 << 4);
    // The program may use its buffer again as soon as the write returns.
    canonical.bytes(64, 5).set(new TextEncoder().encode("again"));
    assert.equal(output.write(2, core(64), core(5)), 5 << 4);
    assert.deepEqual(seen, []);
    await null;
    assert.deepEqual(seen, ["hello", "again"]);
    canonical.bytes(128, 1).fill(9);
    assert.equal(output.readResult(future, core(128)), 0);
    assert.equal(canonical.bytes(128, 1)[0], 0);
    output.drop(2);
  }
});

test("a reader that failed is a closed pipe to the program", async () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    let calls = 0;
    const output = createProgramOutput(canonical, () => { calls++; throw new Error("the page's own"); });
    output.write(2, core(64), core(1));
    output.write(2, core(64), core(1));
    await null;
    assert.equal(calls, 1);
    assert.equal(output.write(2, core(64), core(1)), 1);
    canonical.bytes(128, 16).fill(9);
    output.readResult(3, core(128));
    assert.deepEqual([canonical.bytes(128, 1)[0], canonical.bytes(129, 1)[0], canonical.bytes(130, 1)[0]], [1, 0, 9]);
  }
});
