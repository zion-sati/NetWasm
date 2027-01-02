// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { fillWithRandom, readSystemTime } from "./host-system-values.mjs";

test("the time is the system's", () => {
  assert.ok(Math.abs(readSystemTime() - Date.now()) < 5_000);
});

test("any integer array is filled and returned", () => {
  const values = new BigInt64Array(4);
  assert.equal(fillWithRandom(values), values);
  assert.ok(values.some(value => value !== 0n));
});
