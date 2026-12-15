// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { isStackExhaustion } from "./stack-exhaustion.mjs";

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
  // A cause that can't be read: a proxy that throws when asked for its own properties, and a throwing getter.
  const closed = new Proxy({}, { getOwnPropertyDescriptor() { throw new Error("closed"); } });
  const throwingCause = Object.defineProperty(new Error("outer"), "cause", { get() { throw new Error("no"); } });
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
    closed,
    throwingCause,
    cycle,
    deep,
  ].entries()) {
    assert.equal(isStackExhaustion(error), false, `case ${index}`);
  }
});
