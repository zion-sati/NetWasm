// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { moduleBytes, moduleWithoutId, withInterfaceId } from "./host-app.test-support.mjs";
import { assertSameInterface } from "./host-interface-check.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const check = (bytes, interfaceId = "test-interface") => assertSameInterface(new WebAssembly.Module(bytes), { interfaceId });

test("a module of the host's interface is accepted", () => check(moduleBytes));

test("a module of another build is refused", () => {
  assert.throws(() => check(withInterfaceId("other")), error =>
    error instanceof NetWasmHostError && /come from different builds/.test(error.message));
});

test("a module that lost its id says so", () => {
  assert.throws(() => check(moduleWithoutId), error =>
    error instanceof NetWasmHostError && /has no netwasm\.interface section/.test(error.message));
});
