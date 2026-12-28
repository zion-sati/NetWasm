// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createComponentCallGuard } from "./component-call-guard.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// A core module that imports `call` from "app:data/items" and exports a function that calls it with what it is given.
const caller = new WebAssembly.Module(Uint8Array.of(
  0, 97, 115, 109, 1, 0, 0, 0,
  1, 6, 1, 96, 1, 127, 1, 127,
  2, 23, 1, 14, ...new TextEncoder().encode("app:data/items"), 4, ...new TextEncoder().encode("call"), 0, 0,
  3, 2, 1, 0,
  7, 7, 1, 3, ...new TextEncoder().encode("run"), 0, 1,
  10, 8, 1, 6, 0, 32, 0, 16, 0, 11));

const instantiate = (guard, call) =>
  guard.instantiateCore()(caller, { "app:data/items": { call } }).then(instance => instance.exports.run);

function refusal(guard) {
  try { guard.assertCallable(); } catch (error) {
    assert.equal(error instanceof NetWasmHostError, true);
    return error.message;
  }
  return "callable";
}

test("the component cannot be called while one of its imports runs, and can be after it", async () => {
  const guard = createComponentCallGuard();
  const seen = [];
  const run = await instantiate(guard, value => {
    seen.push(refusal(guard));
    if (value < 0) throw new RangeError("below zero");
    return value * 2;
  });

  assert.equal(refusal(guard), "callable");
  assert.equal(run(21), 42);
  assert.equal(refusal(guard), "callable");
  assert.throws(() => run(-1), RangeError);
  assert.equal(refusal(guard), "callable");
  assert.deepEqual(seen, Array(2).fill("the program cannot be called while it waits for app:data/items.call"));
});

test("an import that calls another one is what the component waits for until it returns", async () => {
  const guard = createComponentCallGuard();
  const seen = [];
  const inner = await instantiate(guard, value => value);
  const outer = await instantiate(guard, value => {
    const result = inner(value);
    seen.push(refusal(guard));
    return result;
  });

  assert.equal(outer(5), 5);
  assert.deepEqual(seen, ["the program cannot be called while it waits for app:data/items.call"]);
  assert.equal(refusal(guard), "callable");
});

test("uses the given instantiation and keeps imports that are not functions", async () => {
  const guard = createComponentCallGuard();
  const module = {};
  const memory = new WebAssembly.Memory({ initial: 1 });
  const requests = [];
  const given = guard.instantiateCore((...request) => { requests.push(request); return "instance"; });

  assert.equal(given(module, { env: { memory } }), "instance");
  assert.equal(given(module), "instance");
  assert.equal(requests[0][0], module);
  assert.equal(requests[0][1].env.memory, memory);
  assert.deepEqual(requests[1][1], {});
});
