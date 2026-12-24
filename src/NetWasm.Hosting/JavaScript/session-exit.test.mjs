// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { NetWasmExitError, NetWasmHostError } from "./managed-errors.mjs";
import { endSessionOnExit } from "./session-exit.mjs";
import { createWasiPlatform, isWasiExit } from "./wasi-platform.mjs";

const exits = code => ({ exitWithCode() { throw Object.freeze({ [Symbol.for("netwasm.wasi.exit")]: true, code }); } });

test("an exit ends the session with an error that has the code", () => {
  for (const [module, code] of [["cm32p2|wasi:cli/exit@0.3", 0], ["cm64p2|wasi:cli/exit@0.3", 7], ["wasi:cli/exit@0.3.2", 255]]) {
    const ended = [];
    const other = { now: () => 1 };
    const providers = endSessionOnExit({ [module]: exits(code), other }, error => ended.push(error));
    assert.equal(Object.isFrozen(providers), true);
    assert.equal(providers.other, other);
    assert.throws(() => providers[module].exitWithCode(code), error => {
      assert.deepEqual(ended, [error]);
      assert.equal(error instanceof NetWasmExitError && error instanceof NetWasmHostError, true);
      assert.equal(error.name, "NetWasmHostError");
      assert.equal(error.exitCode, code);
      assert.equal(error.message, `The program ended with exit code ${code}`);
      return true;
    });
  }
});

test("an exit interface that returns or fails is left as it is", () => {
  const failure = new TypeError("bad status");
  const functions = { limit: 3, exit(status) { assert.equal(this, functions); if (status === this.limit) throw failure; return status; } };
  delete functions.limit;
  Object.defineProperty(functions, "limit", { value: 3 });
  const providers = endSessionOnExit({ "wasi:cli/exit@0.3.2": functions }, () => assert.fail("the session ended"));
  assert.equal(providers["wasi:cli/exit@0.3.2"].exit(4), 4);
  assert.throws(() => providers["wasi:cli/exit@0.3.2"].exit(3), error => error === failure);
});
