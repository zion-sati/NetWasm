// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { getArguments, getEnvironment } from "./host-wasi-environment.mjs";

test("the environment is a list of names and values", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, pair, string } = programMemory(bits);
    getEnvironment(canonical, [{ name: "TZ", value: "Etc/UTC" }, { name: "EMPTY", value: "" }])(core(0));
    const [list, count] = pair(0);
    const size = bits / 8;
    assert.equal(count, 2);
    assert.deepEqual([0, 2, 4, 6].map(offset => string(list + offset * size)), ["TZ", "Etc/UTC", "EMPTY", ""]);
  }
});

test("the arguments are a list of strings", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, pair, string } = programMemory(bits);
    getArguments(canonical, ["app", "--all"])(core(0));
    const [list, count] = pair(0);
    assert.equal(count, 2);
    assert.deepEqual([string(list), string(list + bits / 4)], ["app", "--all"]);
  }
});
