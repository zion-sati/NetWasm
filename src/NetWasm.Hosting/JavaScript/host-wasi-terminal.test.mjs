// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { getNoTerminal } from "./host-wasi-terminal.mjs";

test("a program has no terminal", () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    canonical.view().setUint8(8, 1);
    getNoTerminal(canonical)(core(8));
    assert.equal(canonical.view().getUint8(8), 0);
  }
});
