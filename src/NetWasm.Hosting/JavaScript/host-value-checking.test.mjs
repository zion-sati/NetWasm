// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import {
  checkAny, checkArray, checkObject, checkObjects, checkString, checkStrings,
} from "./host-value-checking.mjs";

test("null and undefined cross as null", () => {
  for (const check of [checkAny, checkArray, checkObject, checkObjects, checkString, checkStrings]) {
    assert.equal(check(null), null);
    assert.equal(check(undefined), null);
  }
});

test("a value of the declared type crosses as it is", () => {
  const object = {};
  for (const [check, value] of [
    [checkString, "text"], [checkObject, object], [checkObject, checkString], [checkAny, 0], [checkAny, object],
    [checkArray, [1, "text"]], [checkStrings, ["text", null, undefined]], [checkObjects, [object, test, null]],
  ]) {
    assert.equal(check(value), value);
  }
});

test("any other value is refused", () => {
  for (const [check, value, message] of [
    [checkString, 1, "string value must be a string or null"],
    [checkObject, "text", "JSObject value must be an object, function, or null"],
    [checkArray, {}, "object[] value must be an array or null"],
    [checkStrings, "text", "string[] value must be an array or null"],
    [checkStrings, ["text", 1], "string[] value must hold strings or null"],
    [checkObjects, [{}, 1], "JSObject[] value must hold objects, functions, or null"],
  ]) {
    assert.throws(() => check(value), { name: "NetWasmHostError", message });
  }
});
