// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createHostTurn } from "./host-turn.mjs";

// The host's MessageChannel, whose ports close with the test: an open one keeps the process alive.
function closingChannel(t) {
  return class extends MessageChannel {
    constructor() {
      super();
      t.after(() => this.port1.close());
    }
  };
}

test("a host turn is setImmediate, else an unclamped MessageChannel message, never scheduler.yield()", async t => {
  let yields = 0;
  const order = [];
  setImmediate(() => order.push("host"));
  await createHostTurn({ scheduler: { yield: async () => { yields++; } }, setImmediate })();
  assert.equal(yields, 0);
  assert.deepEqual(order, ["host"]);
  let clock = 0;
  let timers = 0;
  const turn = createHostTurn({
    MessageChannel: closingChannel(t),
    setTimeout: (action, delay) => { timers++; return setTimeout(action, delay); },
  }, () => clock);
  // The first turn and then one a frame are timers, so a host that runs its messages first still runs its timers.
  for (let index = 0; index < 50; index++) await turn();
  assert.equal(timers, 1);
  clock = 16;
  await turn();
  await turn();
  assert.equal(timers, 2);
});

test("a host turn without setImmediate or MessageChannel is a zero-delay timer", async () => {
  const delays = [];
  const turn = createHostTurn({
    setTimeout: (action, delay) => { delays.push(delay); return setTimeout(action, delay); },
  });
  await turn();
  await turn();
  assert.deepEqual(delays, [0, 0]);
});

test("a MessageChannel host turn without its own clock reads performance.now()", async t => {
  let clock = 5;
  t.mock.method(performance, "now", () => clock);
  let timers = 0;
  const turn = createHostTurn({
    MessageChannel: closingChannel(t),
    setTimeout: (action, delay) => { timers++; return setTimeout(action, delay); },
  });
  await turn();
  await turn();
  assert.equal(timers, 1);
  clock = 21;
  await turn();
  assert.equal(timers, 2);
});
