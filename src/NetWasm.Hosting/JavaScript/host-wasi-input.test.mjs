// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { getNoDirectory } from "./host-wasi-environment.mjs";
import { createEmptyInput } from "./host-wasi-input.mjs";

test("standard input has ended when the program reads it", () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    const input = createEmptyInput(canonical);
    input.open(core(64));
    const [stream, future] = [canonical.view().getInt32(64, true), canonical.view().getInt32(68, true)];
    assert.notEqual(stream, future);
    assert.equal(input.read(stream, core(0), core(16)), 1);
    canonical.view().setUint8(64, 9);
    assert.equal(input.readResult(future, core(64)), 0);
    assert.equal(canonical.view().getUint8(64), 0);
    input.drop(stream);
  }
});

test("a program starts in no directory", () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    canonical.view().setUint8(64, 9);
    getNoDirectory(canonical)(core(64));
    assert.equal(canonical.view().getUint8(64), 0);
  }
});
