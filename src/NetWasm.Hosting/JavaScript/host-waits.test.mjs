// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createCanonicalMemory32, createCanonicalMemory64 } from "./host-canonical-memory.mjs";
import { serveWait } from "./host-served-waits.mjs";
import { waitFor } from "./host-wasi-timer.mjs";
import { createWaits } from "./host-waits.mjs";

const started = 1;
const returned = 2;
const cancelled = 4;

function waitsOf(createMemory = createCanonicalMemory32) {
  const host = { closing: [], memory: new WebAssembly.Memory({ initial: 1 }), exports: {} };
  const canonical = createMemory(host);
  const { waitables, subtasks } = createWaits(host, canonical);
  const heard = [];
  waitables.observe(() => heard.push("event"));
  // A call that is not done yet, joined to `set`.
  const begin = set => {
    const call = { stops: 0 };
    const status = subtasks.start(complete => { call.complete = complete; return () => { call.stops++; }; });
    assert.equal(status & 0xf, started);
    call.handle = status >>> 4;
    if (set !== undefined) waitables.join(call.handle, set);
    return call;
  };
  const result = () => [canonical.view().getUint32(64, true), canonical.view().getUint32(68, true)];
  return { host, waitables, subtasks, heard, begin, result };
}

test("the instance has the program's waits", () => {
  const { host, waitables } = waitsOf();
  assert.equal(host.waits, waitables);
});

test("a call that returned gives its set one event", () => {
  const { waitables, subtasks, heard, begin } = waitsOf();
  const set = waitables.createSet();
  const [first, second] = [begin(set), begin(set)];
  assert.equal(waitables.take(set), undefined);
  second.complete();
  second.complete();
  assert.deepEqual(heard, ["event"]);
  assert.deepEqual(waitables.take(set), [1, second.handle, returned]);
  assert.equal(waitables.take(set), undefined);
  first.complete();
  assert.deepEqual(waitables.take(set), [1, first.handle, returned]);
  subtasks.drop(first.handle);
  assert.throws(() => subtasks.drop(first.handle), WebAssembly.RuntimeError);
});

test("an event waits for the set its call joins", () => {
  const { waitables, begin } = waitsOf();
  const [set, other] = [waitables.createSet(), waitables.createSet()];
  const call = begin();
  call.complete();
  waitables.join(call.handle, set);
  waitables.join(call.handle, other);
  assert.equal(waitables.take(set), undefined);
  waitables.join(call.handle, 0);
  assert.equal(waitables.take(other), undefined);
  waitables.join(call.handle, other);
  assert.deepEqual(waitables.take(other), [1, call.handle, returned]);
});

test("a cancelled call stops its work and gives no event", () => {
  const { waitables, subtasks, heard, begin } = waitsOf();
  const set = waitables.createSet();
  const call = begin(set);
  assert.throws(() => subtasks.drop(call.handle), /before it returns/);
  assert.equal(subtasks.cancel(call.handle), cancelled);
  assert.equal(subtasks.cancel(call.handle), cancelled);
  assert.equal(call.stops, 1);
  call.complete();
  assert.equal(waitables.take(set), undefined);
  assert.deepEqual(heard, []);
  subtasks.drop(call.handle);
  const done = begin(set);
  done.complete();
  assert.equal(subtasks.cancel(done.handle), returned);
  assert.equal(done.stops, 0);
});

for (const [name, createMemory, address] of [["wasm32", createCanonicalMemory32, 64], ["wasm64", createCanonicalMemory64, 64n]]) {
  test(`a wait in place takes an event or ends what it waited for, on ${name}`, () => {
    const { waitables, subtasks, begin, result } = waitsOf(createMemory);
    const set = waitables.createSet();
    const done = begin(set);
    done.complete();
    assert.equal(waitables.waitInPlace(set, address), 1);
    assert.deepEqual(result(), [done.handle, returned]);
    const unfinished = begin(set);
    assert.equal(waitables.waitInPlace(set, address), 0);
    assert.deepEqual(result(), [0, 0]);
    assert.equal(unfinished.stops, 1);
    assert.equal(done.stops, 0);
    subtasks.drop(unfinished.handle);
  });
}

test("an unknown handle is refused", () => {
  const { waitables, subtasks, begin } = waitsOf();
  const call = begin();
  assert.throws(() => waitables.take(99), WebAssembly.RuntimeError);
  assert.throws(() => waitables.join(call.handle, 99), WebAssembly.RuntimeError);
  assert.throws(() => subtasks.cancel(99), WebAssembly.RuntimeError);
});

test("the end of the instance stops the work of every call", () => {
  const { host, waitables, begin } = waitsOf();
  const calls = [begin(waitables.createSet()), begin(), begin()];
  calls[2].complete();
  host.closing.forEach(close => close());
  assert.deepEqual(calls.map(call => call.stops), [1, 1, 0]);
});

test("a timer completes a call after its time", async context => {
  context.mock.timers.enable({ apis: ["setTimeout"] });
  const { waitables, subtasks } = waitsOf();
  const wait = waitFor(subtasks);
  // The set of a call that waits `nanoseconds`.
  const started = nanoseconds => {
    const set = waitables.createSet();
    const handle = wait(nanoseconds) >>> 4;
    waitables.join(handle, set);
    return { handle, isDone: () => waitables.take(set) !== undefined };
  };
  const late = started(1_000_001n);
  context.mock.timers.tick(1);
  assert.equal(late.isDone(), false);
  context.mock.timers.tick(1);
  assert.equal(late.isDone(), true);

  const passed = [started(0n), started(-1n)];
  context.mock.timers.tick(0);
  assert.deepEqual(passed.map(call => call.isDone()), [true, true]);

  // Longer than one timer of the host can wait.
  const long = started(0x80000000n * 1_000_000n);
  context.mock.timers.tick(0x7fffffff);
  assert.equal(long.isDone(), false);
  context.mock.timers.tick(1);
  assert.equal(long.isDone(), true);

  const stopped = started(5_000_000n);
  subtasks.cancel(stopped.handle);
  context.mock.timers.tick(10);
  assert.equal(stopped.isDone(), false);
});

test("the promise of the app's own waitFor completes a call", async () => {
  const { waitables, subtasks } = waitsOf();
  const failures = [];
  const answers = [() => Promise.resolve(), () => undefined, () => Promise.reject(new Error("no timer")),
    () => Promise.reject(new Error("late")), () => Promise.reject()];
  const asked = [];
  const wait = serveWait({ fail: cause => failures.push(cause) }, subtasks, nanoseconds => {
    asked.push(nanoseconds);
    return answers.shift()();
  });
  const set = waitables.createSet();
  const [first, second, failed, cancelledCall] = [-1n, 5n, 6n, 7n].map(nanoseconds => {
    const handle = wait(nanoseconds) >>> 4;
    waitables.join(handle, set);
    return handle;
  });
  assert.deepEqual(asked, [0xffffffffffffffffn, 5n, 6n, 7n]);
  subtasks.cancel(cancelledCall);
  await new Promise(resolve => setImmediate(resolve));
  assert.deepEqual([waitables.take(set)[1], waitables.take(set)[1], waitables.take(set)], [first, second, undefined]);
  assert.deepEqual(failures.map(error => [error.name, error.message, error.cause.message]),
    [["NetWasmHostError", "wasi:clocks/monotonic-clock waitFor failed: no timer", "no timer"]]);
  assert.equal(subtasks.cancel(failed), cancelled);
  wait(8n);
  await new Promise(resolve => setImmediate(resolve));
  assert.match(failures[1].message, /failed: undefined$/);
});
