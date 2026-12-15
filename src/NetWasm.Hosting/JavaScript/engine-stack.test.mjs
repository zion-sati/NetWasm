// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import {
  stackBytesPerLevel,
  stackLevelGrant,
  stackHeadroomBytes,
  stackHeadroomLevels,
} from "./engine-stack.mjs";

test("promises NativeAOT's 32-bit minimum execution stack", () => {
  assert.equal(stackHeadroomBytes, 64 * 1024);
  assert.equal(stackLevelGrant, 256);
  assert.equal(stackBytesPerLevel, 1024);
});

test("vouches for further levels at a shallow depth, however often it is asked", () => {
  // Enough calls for the engine to optimize the probe; it must still use the stack it tries.
  for (let i = 0; i < 20_000; i++) assert.equal(stackHeadroomLevels(), stackLevelGrant);
});

// Recursion that asks at every level is vouched for less and less, then not at all, then told no while the stack still
// has room, so it stops without exhausting it.
function descendUntilRefused(answers) {
  function descend() {
    const levels = stackHeadroomLevels();
    if (answers.at(-1) !== levels) answers.push(levels);
    if (levels < 0) return descendWithoutAsking(200);
    return descend();
  }
  function descendWithoutAsking(depth) {
    return depth === 0 ? 0 : descendWithoutAsking(depth - 1) + 1;
  }
  return descend();
}

test("vouches for fewer levels near the limit, then runs out of headroom, before the engine's stack runs out", () => {
  const answers = [];
  assert.equal(descendUntilRefused(answers), 200);
  assert.deepEqual(answers, [stackLevelGrant, 128, 64, 32, 0, -1]);
});

test("vouches for the full grant again a few questions after the recursion returns", () => {
  descendUntilRefused([]);
  const answers = Array.from({ length: 6 }, () => stackHeadroomLevels());
  assert.deepEqual(answers, [0, 32, 64, 128, stackLevelGrant, stackLevelGrant]);
});

// The probe takes Reflect.apply when it loads, so a copy loaded while it throws something else shows the error left to
// the caller; the copy loaded first keeps the real one.
test("leaves errors other than stack exhaustion to the caller", async (t) => {
  const failure = new TypeError("not a stack");
  const registry = globalThis[Symbol.for("netwasm.host.optionalServices")];
  const served = registry.stack_headroom_levels;
  t.mock.method(Reflect, "apply", () => { throw failure; });
  try {
    const copy = await import("./engine-stack.mjs?apply-throws");
    assert.throws(() => copy.stackHeadroomLevels(), error => error === failure);
  } finally {
    registry.stack_headroom_levels = served;
  }
  t.mock.restoreAll();
  assert.equal(stackHeadroomLevels(), stackLevelGrant);
});

// A generated entry imports this module only for a program that checks the stack; loading it is what serves the check.
test("serves stack_headroom_levels once loaded", () => {
  assert.strictEqual(globalThis[Symbol.for("netwasm.host.optionalServices")].stack_headroom_levels, stackHeadroomLevels);
});
