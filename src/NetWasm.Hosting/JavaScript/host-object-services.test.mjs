// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import {
  boundModule, getProperty, globalObject, hasProperty, setProperty, typeOfProperty,
} from "./host-object-services.mjs";

test("a property is read, written, looked for and named by its type", () => {
  const object = Object.create({ inherited: 1 });
  assert.equal(setProperty(object, "name", "value"), undefined);
  assert.equal(getProperty(object, "name"), "value");
  assert.equal(hasProperty(object, "inherited"), true);
  assert.equal(hasProperty(object, "missing"), false);
  assert.equal(typeOfProperty(object, "name"), "string");
  assert.equal(typeOfProperty(object, "missing"), "undefined");
});

test("JSHost finds the global object and the modules the host bound", () => {
  const module = {};
  assert.equal(globalObject(), globalThis);
  assert.equal(boundModule({ module })("module"), module);
  assert.equal(boundModule({ module })("toString"), null);
});
