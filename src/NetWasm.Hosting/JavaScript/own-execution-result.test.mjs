// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { assertExecutionResult } from "./execution-result.mjs";
import { executionFailure, failedExecutionResult, normalExecutionResult, withCleanupFailures } from "./own-execution-result.mjs";

const failed = cause => failedExecutionResult("hostFailure", "execution", "host.command-invoke", "The run failed.", cause);
const cleanup = message => executionFailure("cleanup", "host.interop-close", "The host could not close.", new Error(message));

test("every result a host writes passes the checks of results from elsewhere", () => {
  const causes = [undefined, null, 0, "", " \n ", "a\u0000b\u0085c", new Error(""), new Error("x".repeat(3000)), `${"y".repeat(1022)}  z`,
    new Error("first\nsecond"), { message: 7 }, { toString() { throw new Error("hostile"); } }];
  const results = [normalExecutionResult(0), normalExecutionResult(-0x80000000), normalExecutionResult(0x7fffffff),
    ...causes.map(failed)];
  for (const result of results) {
    for (const closed of [result, withCleanupFailures(result, [cleanup("first")]), withCleanupFailures(result, [cleanup("first"), cleanup("second")])]) {
      assert.doesNotThrow(() => assertExecutionResult(closed));
      assert.ok(Object.isFrozen(closed) && Object.isFrozen(closed.cleanupFailures));
      assert.ok(closed.primaryFailure === null || Object.isFrozen(closed.primaryFailure));
    }
  }
});

test("a failed cleanup fails a normal run and follows the failure of any other", () => {
  const first = cleanup("first");
  const second = cleanup("second");
  const normal = normalExecutionResult(3);
  assert.equal(withCleanupFailures(normal, []), normal);
  const stuck = withCleanupFailures(normal, [first, second]);
  assert.equal(stuck.completionKind, "hostFailure");
  assert.equal(stuck.exitCode, null);
  assert.equal(stuck.primaryFailure, first);
  assert.deepEqual(stuck.cleanupFailures, [second]);

  const outcome = failed(new Error("broken"));
  const closed = withCleanupFailures(withCleanupFailures(outcome, [first]), [second]);
  assert.equal(closed.primaryFailure, outcome.primaryFailure);
  assert.deepEqual(closed.cleanupFailures, [first, second]);
});
