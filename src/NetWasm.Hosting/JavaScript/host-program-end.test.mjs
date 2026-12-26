// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { endProgram } from "./host-program-end.mjs";
import { NetWasmManagedError } from "./managed-errors.mjs";

const end = message => {
  const halted = [];
  const events = [{ typeId: 31, message }];
  let thrown;
  try {
    endProgram({ consumeTerminalEvent: () => events.pop() }, cause => halted.push(cause))();
  } catch (error) {
    thrown = error;
  }
  assert.deepEqual(events, []);
  assert.deepEqual(halted, [thrown]);
  assert.equal(thrown instanceof NetWasmManagedError, true);
  assert.equal(thrown.managedType, 31);
  return thrown.message;
};

test("the program ends with the exception it reported", () => assert.equal(end("one"), "one"));

test("an exception without a message goes by its type", () => assert.equal(end(null), "managed type#31"));
