// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createCallbackRegistry, enterCallback, givingCallbacks, subscribe, subscribePromise } from "./host-callbacks.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";

function createHost() {
  const handles = createInteropHandleTable();
  const host = {
    registered: [], released: [], delivered: 0, handles, errors: createJavaScriptErrorChannel(handles),
    memory: new WebAssembly.Memory({ initial: 1 }),
    assertDeliverable() {},
    deliver(action) { host.delivered++; action(); },
    releaseManaged: handle => host.released.push(handle),
  };
  host.callbackRegistry = { register: (value, handle) => host.registered.push([value, handle]) };
  return host;
}

// A maker of functions that give their callback's handle and the arguments.
const make = host => callback => (...given) => {
  enterCallback(host, callback, "run", given.length, 2);
  return [callback.handle, ...given];
};

const stored = host => new DataView(host.memory.buffer).getInt32(16, true);
const settled = () => new Promise(resolve => setImmediate(resolve));

test("a call checks its callback, the session and its arguments", () => {
  const calls = [];
  const host = { assertDeliverable: () => calls.push("open") };
  enterCallback(host, { handle: 5 }, "run", 1, 2);
  assert.throws(() => enterCallback(host, { handle: 5 }, "run", 3, 2),
    { name: "NetWasmHostError", message: "managed callback run received an invalid argument count" });
  assert.deepEqual(calls, ["open", "open"]);
  assert.throws(() => enterCallback(host, { handle: 0 }, "run", 0, 2),
    { name: "NetWasmHostError", message: "managed callback run was called after its release" });
  assert.equal(calls.length, 2);
});

test("a delegate JavaScript owns lives until its function is collected", () => {
  const host = createHost();
  let given;
  const line = givingCallbacks(host, 0, [[1, make(host)]], (...values) => {
    given = values;
    return 0;
  });
  assert.equal(line(3, 7, 64), 0);
  assert.deepEqual([given[0], given[2]], [3, 64]);
  assert.ok(Object.isFrozen(given[1]));
  assert.deepEqual(given[1]("x"), [7, "x"]);
  assert.deepEqual(host.registered, [[given[1], 7]]);
  assert.deepEqual(host.released, []);
});

test("a failed import's delegates end with it", () => {
  const host = createHost();
  let given;
  const line = givingCallbacks(host, 0, [[0, make(host)]], value => {
    given = value;
    return 1;
  });
  assert.equal(line(7), 1);
  assert.deepEqual([host.released, host.registered], [[7], []]);
  assert.throws(() => given(), /called after its release/);
});

test("the registry releases a collected function's handle, where the engine has one", () => {
  const host = createHost();
  let collect;
  createCallbackRegistry(host, class { constructor(action) { collect = action; } register() {} });
  collect(9);
  assert.deepEqual(host.released, [9]);
  assert.equal(createCallbackRegistry(host, null).register(() => {}, 9), undefined);
  host.callbackRegistry = undefined;
  givingCallbacks(host, 0, [[0, make(host)]], () => 0)(4);
  assert.ok(host.callbackRegistry instanceof FinalizationRegistry);
});

test("a subscription owns its delegate and releases it when it ends", () => {
  const host = createHost();
  let given, disposed = 0;
  subscribe(host, 16, [[7, make(host)]], ([callback]) => {
    given = callback;
    return { dispose() { disposed++; } };
  });
  assert.deepEqual(given(), [7]);
  host.handles.releaseSubscription(stored(host));
  assert.deepEqual([disposed, host.released], [1, [7]]);
  assert.throws(() => given(), /called after its release/);
  subscribe(host, 16, [], () => Object.assign(() => {}, { dispose() {} }));
  host.handles.releaseSubscription(stored(host));
  assert.deepEqual(host.released, [7]);
});

test("the program releases the delegate of an import that gave no subscription", () => {
  for (const value of [null, undefined, 1, {}, () => {}]) {
    const host = createHost();
    let given;
    assert.throws(() => subscribe(host, 16, [[7, make(host)]], ([callback]) => {
      given = callback;
      return value;
    }), { name: "NetWasmHostError", message: /must return an object with dispose\(\)/ });
    assert.deepEqual([host.released, host.handles.count], [[], 0]);
    assert.throws(() => given(), /called after its release/);
  }
});

test("a promise calls the delegate for its outcome", async () => {
  const host = createHost(), calls = [];
  const record = name => () => (...given) => { calls.push([name, ...given]); };
  const start = promise => subscribePromise(host, 16, [[1, record("yes")], [2, record("no")]], () => promise);
  start(5);
  start(Promise.reject(new Error("refused")));
  await settled();
  assert.deepEqual([calls, host.delivered], [[["yes", 5], ["no"]], 2]);
  assert.equal(host.errors.hasExportFailure(), false);
  assert.equal(host.handles.heldErrorCount, 0);
});

test("a promise's subscription that ended first calls none", async () => {
  const host = createHost();
  for (const promise of [Promise.resolve(1), Promise.reject(new Error())]) {
    subscribePromise(host, 16, [[1, () => assert.fail], [2, () => assert.fail]], () => promise);
    host.handles.releaseSubscription(stored(host));
  }
  await settled();
  assert.deepEqual([host.delivered, host.released], [0, [1, 2, 1, 2]]);
});
