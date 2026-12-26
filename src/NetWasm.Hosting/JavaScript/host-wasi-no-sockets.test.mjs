// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { refuseLookup, refuseSocket, unexpectedSocket } from "./host-wasi-no-sockets.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const answer = (canonical, address) =>
  [canonical.view().getUint8(address), canonical.view().getUint8(address + canonical.pointerSize)];

test("a new socket is not supported", () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    assert.equal(refuseSocket(canonical)(0, core(64)), undefined);
    assert.deepEqual(answer(canonical, 64), [1, 1]);
  }
});

test("a name lookup is done at once and fails for good", () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    assert.equal(refuseLookup(canonical)(core(0), core(9), core(64)), 2);
    assert.deepEqual(answer(canonical, 64), [1, 4]);
  }
});

test("a call on a socket is the host's fault", () => assert.throws(unexpectedSocket, NetWasmHostError));
