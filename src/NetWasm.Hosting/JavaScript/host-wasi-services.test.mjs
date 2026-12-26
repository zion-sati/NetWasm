// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { NetWasmExitError, NetWasmHostError } from "./managed-errors.mjs";
import { monotonicNow, systemNow } from "./host-wasi-clock.mjs";
import { exitWithCode } from "./host-wasi-exit.mjs";
import { getRandomBytes, getRandomU64 } from "./host-wasi-random.mjs";
import { unexpectedWait } from "./host-wasi-wait.mjs";

test("the monotonic clock counts nanoseconds and does not go back", () => {
  const first = monotonicNow();
  assert.equal(typeof first, "bigint");
  assert.ok(monotonicNow() >= first);
});

test("the wall clock is seconds since 1970 and nanoseconds", () => {
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    const read = now => {
      systemNow(canonical, () => now)(core(64));
      return [canonical.view().getBigInt64(64, true), canonical.view().getUint32(72, true)];
    };
    assert.deepEqual(read(1500), [1n, 500_000_000]);
    // Before 1970 the seconds round down, so the nanoseconds stay positive.
    assert.deepEqual(read(-500), [-1n, 500_000_000]);
  }
});

test("random bytes are filled in pieces no larger than the host allows", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, pair } = programMemory(bits);
    const pieces = [];
    const fill = bytes => { pieces.push(bytes.length); return bytes.fill(7); };
    getRandomBytes(canonical, fill)(65540n, core(0));
    const [address, count] = pair(0);
    assert.deepEqual(pieces, [65536, 4]);
    assert.equal(count, 65540);
    assert.equal(canonical.bytes(address, count).every(value => value === 7), true);
    assert.throws(() => getRandomBytes(canonical, fill)(-1n, core(0)), RangeError);
  }
});

test("a random number is a whole i64", () => {
  assert.equal(getRandomU64(values => { values[0] = -5n; return values; })(), -5n);
  assert.equal(typeof getRandomU64(values => crypto.getRandomValues(values))(), "bigint");
});

test("exit ends the session before its error unwinds the program", () => {
  const ended = [];
  assert.throws(() => exitWithCode(error => ended.push(error))(3), error => {
    assert.ok(error instanceof NetWasmExitError);
    assert.equal(error.exitCode, 3);
    assert.deepEqual(ended, [error]);
    return true;
  });
});

test("a wait that cannot happen is an error, not a hang", () => {
  assert.throws(unexpectedWait, NetWasmHostError);
});
