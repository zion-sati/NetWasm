// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { globalFunction, hostFunction, hostModule } from "./host-function.mjs";

test("a function is found on its owner and keeps it as this", () => {
  const modules = { app: { Format: { mark: "!", wrap(text) { return text + this.mark; } } } };
  assert.equal(hostFunction(modules, "app", "Format.wrap", undefined)("a"), "a!");
});

test("each call is observed before it runs", () => {
  const calls = [];
  const add = hostFunction({ app: { add: (a, b) => { calls.push("add"); return a + b; } } }, "app", "add", () => calls.push("observed"));
  assert.deepEqual(calls, []);
  assert.equal(add(2, 3), 5);
  assert.deepEqual(calls, ["observed", "add"]);
});

test("a function that is not there is named", () => {
  assert.throws(() => hostFunction({}, "toString", "f"), { message: "missing host module toString" });
  assert.throws(() => hostFunction({ app: {} }, "app", "f"), { message: "missing host service app.f" });
  assert.throws(() => globalFunction("globalThis.noSuchThing"), { message: "missing global function globalThis.noSuchThing" });
});

test("a module is found by its name", () => {
  const app = {};
  assert.equal(hostModule({ app }, "app"), app);
  assert.throws(() => hostModule({ app }, "toString"), { message: "missing host module toString" });
});

test("a global function is found by its path", () => {
  assert.equal(globalFunction("globalThis.Math.max")(1, 4), 4);
});
