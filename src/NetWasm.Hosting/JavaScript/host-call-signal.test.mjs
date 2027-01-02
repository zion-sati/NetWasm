// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { abandonOnAbort, takeSignal } from "./host-call-signal.mjs";

test("options after the last argument give the signal, and nothing else counts as options", () => {
  const { signal } = new AbortController();
  const given = [1, { signal }];
  assert.equal(takeSignal(given, 1), signal);
  assert.deepEqual(given, [1]);
  assert.equal(takeSignal([1, {}], 1), null);
  const early = [{ signal }];
  assert.equal(takeSignal(early, 1), null);
  assert.equal(early.length, 1);
});

test("options of another shape are refused", () => {
  for (const options of [null, 1, { signal: null, other: 1 }, { [Symbol("s")]: 1 }]) {
    assert.throws(() => takeSignal([options], 0), { message: "managed export call options are invalid" });
  }
  assert.throws(() => takeSignal([{ signal: {} }], 0), { message: "managed export call signal must be an AbortSignal" });
});

test("a caller stops waiting when its signal aborts, and otherwise gets the outcome", async () => {
  const controller = new AbortController(), reason = new Error("stop");
  const waiting = abandonOnAbort(controller.signal, new Promise(() => {}));
  controller.abort(reason);
  await assert.rejects(waiting, error => error === reason);
  const { signal } = new AbortController();
  assert.equal(await abandonOnAbort(signal, Promise.resolve(7)), 7);
  await assert.rejects(abandonOnAbort(signal, Promise.reject(reason)), error => error === reason);
  const completion = Promise.resolve();
  assert.equal(abandonOnAbort(null, completion), completion);
});
