// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createEventLoop } from "./host-event-loop.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// A loop whose steps give `outcomes` in turn, and the host's turns, which the test ends.
function loopOf(...outcomes) { return waitingLoopOf(undefined, ...outcomes); }

function waitingLoopOf(waits, ...outcomes) {
  const steps = [];
  const failures = [];
  const turns = [];
  let created = 0;
  const step = name => (...values) => {
    steps.push([name, ...values]);
    const outcome = outcomes.shift();
    if (outcome instanceof Error) throw outcome;
    return outcome;
  };
  const loop = createEventLoop({
    run: step("run"),
    resume: step("resume"),
    createTurn() {
      created++;
      return () => new Promise(resolve => turns.push(resolve));
    },
    waits,
    onFailure: error => failures.push(error),
  });
  return {
    loop, steps, failures, turns,
    created: () => created,
    async endTurn() { turns.shift()(); await null; await null; },
  };
}

test("a loop with no work left ends without a turn of the host", () => {
  const state = loopOf(0, 0);
  state.loop.turn();
  state.loop.turn();
  assert.deepEqual(state.steps, [["run"], ["run"]]);
  assert.equal(state.created(), 0);
});

test("a loop that yields goes on after a turn, which takes the calls made meanwhile", async () => {
  const state = loopOf(1 | (4 << 4), 1, 0, 0);
  state.loop.turn();
  state.loop.turn();
  assert.deepEqual(state.steps, [["run"]]);
  await state.endTurn();
  await state.endTurn();
  assert.deepEqual(state.steps, [["run"], ["resume", 0, 0, 0], ["resume", 0, 0, 0]]);
  assert.equal(state.created(), 1);
  state.loop.turn();
  assert.deepEqual(state.steps.at(-1), ["run"]);
});

test("a failure stops the loop for good", async () => {
  const failure = new Error("trap");
  const state = loopOf(1, failure);
  state.loop.turn();
  await state.endTurn();
  state.loop.turn();
  assert.deepEqual(state.failures, [failure]);
  assert.equal(state.steps.length, 2);
});

test("a stopped loop does not enter the program again", async () => {
  const state = loopOf(1);
  state.loop.turn();
  state.loop.stop();
  await state.endTurn();
  assert.equal(state.steps.length, 1);
});

test("a loop that waits for an event is a failure", () => {
  const state = loopOf(2);
  state.loop.turn();
  assert.ok(state.failures[0] instanceof NetWasmHostError);
});

test("an outcome the host does not know is a failure", () => {
  const state = loopOf(9);
  state.loop.turn();
  assert.match(state.failures[0].message, /returned 9/);
});

// Waits whose set 4 has `events`.
function waitsWith(...events) {
  const waits = {
    asked: [],
    observe(listener) { waits.listener = listener; },
    take(set) { waits.asked.push(set); return events.shift(); },
    raise(event) { events.push(event); waits.listener(); },
  };
  return waits;
}
const waitOn4 = 2 | (4 << 4);
const event = [1, 7, 2];

test("a loop that waits goes on with each event of its set", async () => {
  const waits = waitsWith(event);
  const state = waitingLoopOf(waits, waitOn4, waitOn4, 0);
  state.loop.turn();
  assert.deepEqual(state.steps, [["run"]]);
  await null;
  assert.deepEqual(state.steps, [["run"], ["resume", ...event]]);
  await null;
  assert.equal(state.steps.length, 2);
  waits.raise([1, 8, 2]);
  assert.deepEqual(state.steps.at(-1), ["resume", 1, 8, 2]);
  // The loop ended, so an event is left to its next run.
  const asked = waits.asked.length;
  waits.raise(event);
  assert.equal(waits.asked.length, asked);
  assert.deepEqual([...new Set(waits.asked)], [4]);
});

test("a call made during a wait runs the loop at once", async () => {
  const waits = waitsWith();
  const state = waitingLoopOf(waits, waitOn4, 0);
  state.loop.turn();
  state.loop.turn();
  assert.deepEqual(state.steps, [["run"], ["run"]]);
  await null;
  assert.deepEqual(waits.asked, []);
});

test("a loop that yields takes an event of the set it names", async () => {
  const waits = waitsWith(event);
  const state = waitingLoopOf(waits, 1 | (4 << 4), 1, 0);
  state.loop.turn();
  waits.listener();
  assert.equal(state.steps.length, 1);
  await state.endTurn();
  await state.endTurn();
  assert.deepEqual(state.steps, [["run"], ["resume", ...event], ["resume", 0, 0, 0]]);
  assert.deepEqual(waits.asked, [4]);
});

test("a stopped loop takes no event", async () => {
  const waits = waitsWith(event);
  const state = waitingLoopOf(waits, waitOn4);
  state.loop.turn();
  state.loop.stop();
  await null;
  waits.listener();
  assert.deepEqual(waits.asked, []);
  assert.equal(state.steps.length, 1);
});
