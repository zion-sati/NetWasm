// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { selectClock, selectRandom } from "./host-platform-hooks.mjs";

test("the host's clock is the system's", () => {
  assert.ok(Math.abs(selectClock(undefined)() - Date.now()) < 5_000);
});

test("a page's clock is checked", () => {
  assert.equal(selectClock(() => 12.5)(), 12.5);
  for (const value of ["1", Number.NaN, -1]) {
    assert.throws(selectClock(() => value), /now\(\) must return non-negative epoch milliseconds/);
  }
});

test("the host's random source fills any integer array", () => {
  assert.ok(selectRandom(undefined)(new Uint8Array(32)).some(value => value !== 0));
});

test("a page's random source gets the array's own bytes", () => {
  const random = selectRandom(bytes => bytes.fill(1));
  assert.deepEqual(random(new BigInt64Array(1)), BigInt64Array.of(0x0101010101010101n));
  const all = new Uint8Array(4);
  random(all.subarray(1, 3));
  assert.deepEqual(all, Uint8Array.of(0, 1, 1, 0));
});
