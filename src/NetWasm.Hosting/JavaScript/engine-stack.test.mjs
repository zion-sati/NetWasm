// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import {
  isStackExhaustion,
  stackBytesPerCheck,
  stackCheckGrant,
  stackHeadroomBytes,
  stackHeadroomChecks,
} from "./engine-stack.mjs";

test("promises NativeAOT's 32-bit minimum execution stack", () => {
  assert.equal(stackHeadroomBytes, 64 * 1024);
  assert.equal(stackCheckGrant, 256);
  assert.equal(stackBytesPerCheck, 1024);
});

test("vouches for further checks at a shallow depth, however often it is asked", () => {
  // Enough calls for the engine to optimize the probe; it must still use the stack it tries.
  for (let i = 0; i < 20_000; i++) assert.equal(stackHeadroomChecks(), stackCheckGrant);
});

// Recursion that asks at every level is vouched for less and less, then not at all, then told no while the stack still
// has room, so it stops without exhausting it.
function descendUntilRefused(answers) {
  function descend() {
    const checks = stackHeadroomChecks();
    if (answers.at(-1) !== checks) answers.push(checks);
    if (checks < 0) return descendWithoutAsking(200);
    return descend();
  }
  function descendWithoutAsking(depth) {
    return depth === 0 ? 0 : descendWithoutAsking(depth - 1) + 1;
  }
  return descend();
}

test("vouches for fewer checks near the limit, then runs out of headroom, before the engine's stack runs out", () => {
  const answers = [];
  assert.equal(descendUntilRefused(answers), 200);
  assert.deepEqual(answers, [stackCheckGrant, 128, 64, 32, 0, -1]);
});

test("vouches for the full grant again a few questions after the recursion returns", () => {
  descendUntilRefused([]);
  const answers = Array.from({ length: 6 }, () => stackHeadroomChecks());
  assert.deepEqual(answers, [0, 32, 64, 128, stackCheckGrant, stackCheckGrant]);
});

test("leaves errors other than stack exhaustion to the caller", (t) => {
  const failure = new TypeError("not a stack");
  t.mock.method(Reflect, "apply", () => { throw failure; });
  assert.throws(() => stackHeadroomChecks(), error => error === failure);
});

test("recognizes each engine's stack exhaustion, directly or as a cause", () => {
  let engineError;
  const recurse = () => recurse() + 1;
  try {
    recurse();
  } catch (error) {
    engineError = error;
  }
  const spiderMonkey = Object.assign(new Error("too much recursion"), { name: "InternalError" });

  for (const error of [
    engineError,
    new RangeError("Maximum call stack size exceeded"),
    new RangeError("Maximum call stack size exceeded."),
    spiderMonkey,
    new Error("outer", { cause: new Error("middle", { cause: new RangeError("Maximum call stack size exceeded") }) }),
  ]) {
    assert.equal(isStackExhaustion(error), true, String(error));
  }
});

test("does not mistake other failures for stack exhaustion", () => {
  const unreadable = new Proxy({}, { get() { throw new Error("unreadable"); } });
  const cycle = new Error("cycle");
  cycle.cause = new Error("back", { cause: cycle });
  let deep = new RangeError("Maximum call stack size exceeded");
  for (let i = 0; i < 8; i++) deep = new Error("wrapper", { cause: deep });

  for (const [index, error] of [
    undefined,
    null,
    "Maximum call stack size exceeded",
    new RangeError("Invalid array length"),
    new TypeError("Maximum call stack size exceeded"),
    Object.assign(new Error("too much recursion!"), { name: "InternalError" }),
    { name: "RangeError", message: 7 },
    unreadable,
    cycle,
    deep,
  ].entries()) {
    assert.equal(isStackExhaustion(error), false, `case ${index}`);
  }
});
