// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { isEngineCrash } from "./engine-crash.mjs";
import { NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";

test("a trap and a call stack that ran out are the engine's own", () => {
  assert.equal(isEngineCrash(new WebAssembly.RuntimeError("unreachable")), true);
  assert.equal(isEngineCrash(new RangeError("Maximum call stack size exceeded")), true);
});

test("a managed or host error is not, whatever caused it", () => {
  const trap = new WebAssembly.RuntimeError("unreachable");
  const exhausted = new RangeError("Maximum call stack size exceeded");
  for (const error of [
    new NetWasmManagedError("run", { cause: trap }), new NetWasmManagedError("run", { cause: exhausted }),
    new NetWasmHostError("closed", { cause: exhausted }), new Error("ordinary"), new RangeError("index"), undefined, null,
  ]) assert.equal(isEngineCrash(error), false, String(error));
});
