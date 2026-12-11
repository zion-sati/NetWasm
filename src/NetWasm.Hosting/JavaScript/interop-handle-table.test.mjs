// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { createInteropHandleTable } from "./interop-handle-table.mjs";

test("owns, reuses, and deterministically closes ordinary handles", () => {
  const table = createInteropHandleTable();
  const first = table.acquire("first");
  const second = table.acquire({ value: 2 });
  assert.deepEqual([first, second, table.count], [1, 2, 2]);
  assert.equal(table.get(first), "first");
  table.release(first);
  assert.equal(table.count, 1);
  assert.throws(() => table.get(first), /stale/);
  assert.equal(table.acquire("reused"), first);
  assert.equal(table.get(first), "reused");
  table.dispose();
  assert.equal(table.count, 0);
  assert.throws(() => table.acquire("late"), /unavailable/);
  assert.throws(() => table.get(second), /stale/);
  assert.throws(() => table.release(second), /stale/);
  table.releaseSubscription(second);
});

test("holds null and undefined like any value, and never issued handles are stale", () => {
  const table = createInteropHandleTable();
  const empty = table.acquire(undefined);
  const nothing = table.acquire(null);
  assert.deepEqual([table.get(empty), table.get(nothing), table.count], [undefined, null, 2]);
  for (const handle of [0, 3, 0xffff_ffff]) {
    assert.throws(() => table.get(handle), /stale/);
    assert.throws(() => table.release(handle), /stale/);
  }
  table.release(empty);
  assert.throws(() => table.release(empty), /stale/);
  assert.equal(table.count, 1);
  assert.equal(table.get(nothing), null);
});

test("a handle reused after a subscription keeps none of the subscription's callbacks", () => {
  const calls = [];
  const table = createInteropHandleTable();
  const subscription = table.acquireSubscription(
    { dispose() { calls.push("dispose"); } }, [() => calls.push("callback")]);
  // Released as an ordinary handle, as an import failure does: nothing is disposed.
  table.release(subscription);
  const reused = table.acquire({ dispose() { calls.push("plain dispose"); } });
  assert.equal(reused, subscription);
  table.releaseSubscription(reused);
  assert.throws(() => table.get(reused), /stale/);
  table.acquire("again");
  table.dispose();
  assert.deepEqual(calls, ["plain dispose"]);
});

test("counts the errors exceptions hold apart from the handles values own", () => {
  const table = createInteropHandleTable();
  const value = table.acquire("value");
  const error = table.acquireHeldError(new Error("held"));
  assert.deepEqual([table.count, table.heldErrorCount], [2, 1]);
  table.release(error);
  assert.deepEqual([table.count, table.heldErrorCount], [1, 0]);
  table.release(value);
  assert.deepEqual([table.count, table.heldErrorCount], [0, 0]);
});

test("releases subscriptions and managed callbacks exactly once", () => {
  const calls = [];
  const table = createInteropHandleTable({ maximumHandle: 3 });
  const first = table.acquireSubscription(
    { dispose() { calls.push("dispose"); } },
    [() => calls.push("first"), () => calls.push("second")]);
  table.releaseSubscription(first);
  table.releaseSubscription(first);
  assert.deepEqual(calls, ["dispose", "first", "second"]);
  assert.equal(table.acquire("replacement"), first);

  table.acquireSubscription({}, undefined);
  table.dispose();
  assert.deepEqual(calls, ["dispose", "first", "second"]);
});

test("continues closing after a subscription release fails", () => {
  const calls = [];
  const table = createInteropHandleTable({ maximumHandle: 2 });
  table.acquireSubscription({ dispose() { throw new Error("failed"); } }, [
    () => calls.push("callback"),
  ]);
  table.acquireSubscription({ dispose() { calls.push("remaining"); } }, []);
  table.dispose();
  assert.deepEqual(calls, ["callback", "remaining"]);
});

test("enforces the configured nonzero i32 allocation space", () => {
  const table = createInteropHandleTable({ maximumHandle: 1 });
  assert.equal(table.acquire("only"), 1);
  assert.throws(() => table.acquire("overflow"), /exhausted/);
  table.release(1);
  assert.equal(table.acquire("reused"), 1);
  for (const handle of [1.5, Number.NaN]) {
    assert.throws(() => table.get(handle), /must be an i32/);
  }
  assert.throws(() => table.release(-1), /stale.*4294967295/);
});

test("rejects malformed handle-table options", () => {
  for (const value of [
    null,
    [],
    {},
    { maximumHandle: 0 },
    { maximumHandle: 0x1_0000_0000 },
    { maximumHandle: 1.5 },
    { maximumHandle: 1, extra: true },
    { maximumHandle: 1, [Symbol("invalid")]: true },
    Object.create({ maximumHandle: 1 }),
    Object.defineProperty({}, "maximumHandle", { enumerable: true, get: () => 1 }),
  ]) {
    assert.throws(() => createInteropHandleTable(value), TypeError);
  }
});

// Released handles are reused before a new one is issued, so the table never grows past the most handles live at
// once, and a reused handle carries none of its former kind.
test("reuses released handles before issuing new ones and keeps no former kind", () => {
  const table = createInteropHandleTable({ maximumHandle: 1000 });
  const handles = [];
  for (let index = 0; index < 1000; index++) handles.push(table.acquireHeldError(new Error(`${index}`)));
  assert.throws(() => table.acquire("overflow"), /exhausted/);
  for (const handle of handles) table.release(handle);
  assert.deepEqual([table.count, table.heldErrorCount], [0, 0]);
  const reused = new Set();
  for (let index = 0; index < 1000; index++) reused.add(table.acquire(index));
  assert.deepEqual([reused.size, Math.min(...reused), Math.max(...reused)], [1000, 1, 1000]);
  assert.deepEqual([table.count, table.heldErrorCount], [1000, 0]);
  assert.throws(() => table.acquire("overflow"), /exhausted/);
});

// A subscription's dispose may release other handles, or take new ones, while the table closes; each subscription is
// still disposed and its callbacks released exactly once.
test("closes every subscription once when one releases others while the table is disposed", () => {
  const calls = [];
  const table = createInteropHandleTable();
  let second;
  let third;
  table.acquireSubscription({
    dispose() {
      calls.push("first");
      table.releaseSubscription(third);
      table.release(second);
      table.acquire("taken while closing");
    },
  }, [() => calls.push("first callback")]);
  second = table.acquireSubscription({ dispose() { calls.push("second"); } }, [() => calls.push("second callback")]);
  third = table.acquireSubscription({ dispose() { calls.push("third"); } }, [() => calls.push("third callback")]);
  table.dispose();
  assert.deepEqual(calls, ["first", "third", "third callback", "first callback"]);
  assert.equal(table.count, 0);
  assert.throws(() => table.get(third), /stale/);
  table.releaseSubscription(third);
  table.dispose();
  assert.deepEqual(calls, ["first", "third", "third callback", "first callback"]);
});
