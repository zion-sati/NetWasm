// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { createContractError } from "./contract-error.mjs";
import { reportUnexpectedFailure } from "./unexpected-failure.mjs";

test("gives an unexpected failure's whole value to the diagnostic stream with its code", t => {
  const reports = t.mock.method(console, "error", () => {});
  const trap = new WebAssembly.RuntimeError("memory access out of bounds");
  const cause = new Error("outer", { cause: trap });

  reportUnexpectedFailure("host.command-invoke", cause);

  assert.equal(reports.mock.callCount(), 1);
  // The error itself, not its message: the console prints its stack and cause chain.
  assert.deepEqual(reports.mock.calls[0].arguments, ["NetWasm host.command-invoke:", cause]);
});

test("reports a thrown value that is not an error", t => {
  const reports = t.mock.method(console, "error", () => {});

  for (const cause of ["text", null, 7]) reportUnexpectedFailure("host.raw-execution", cause);

  assert.deepEqual(reports.mock.calls.map(call => call.arguments[1]), ["text", null, 7]);
});

test("a deliberate contract rejection or no caught value reports nothing", t => {
  const reports = t.mock.method(console, "error", () => {});

  reportUnexpectedFailure("host.contract", createContractError("request is invalid", new TypeError("x")));
  reportUnexpectedFailure("host.launcher-identity", undefined);

  assert.equal(reports.mock.callCount(), 0);
});
