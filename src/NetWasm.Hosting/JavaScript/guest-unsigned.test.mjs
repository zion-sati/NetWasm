// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { guestUnsigned } from "./guest-unsigned.mjs";

test("reads a wasm32 value as unsigned, whichever sign JavaScript gave it", () => {
  assert.equal(guestUnsigned(0), 0);
  assert.equal(guestUnsigned(0x7fff_ffff), 0x7fff_ffff);
  assert.equal(guestUnsigned(-0x8000_0000), 0x8000_0000);
  assert.equal(guestUnsigned(-1), 0xffff_ffff);
  assert.equal(guestUnsigned(0xffff_ffff), 0xffff_ffff);
});

test("reads a wasm64 value as unsigned", () => {
  assert.equal(guestUnsigned(0x1_0000_0000n), 0x1_0000_0000);
  assert.equal(guestUnsigned(-1n), 2 ** 64);
});

test("makes anything that is no guest value NaN", () => {
  for (const value of [-0x8000_0001, 0x1_0000_0000, 1.5, Number.NaN, "16", undefined, null]) {
    assert.ok(Number.isNaN(guestUnsigned(value)), String(value));
  }
});
