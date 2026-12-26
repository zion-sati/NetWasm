// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Runs a program's event loop after each call into it, in a generated host. The loop ends once no work is left, stops for a
// turn of the host's own event loop, or waits for an event. A call made during that turn leaves its work to what follows
// the turn. A call made during a wait runs the loop at once.

import { NetWasmHostError } from "./managed-errors.mjs";

const exited = 0;
const yielded = 1;
const waiting = 2;
const noEvent = Object.freeze([0, 0, 0]);

// `run` starts the loop and `resume` continues it. `createTurn` makes the action that waits for a turn of the host.
// `waits` has the events of the waitable sets. It is undefined for a program that has nothing to wait for.
export function createEventLoop({ run, resume, createTurn, waits, onFailure }) {
  let hostTurn;
  let yielding = false;
  let stopped = false;
  // The set the program waits for an event of, while it does.
  let waitedSet;

  function advance(step) {
    if (stopped) return;
    waitedSet = undefined;
    try {
      const code = step();
      const next = nextSteps[code & 0xf];
      if (next === undefined) throw new NetWasmHostError(`The program's event loop returned ${code}, which this host does not know`);
      next(code >>> 4);
    } catch (error) {
      stopped = true;
      onFailure(error);
    }
  }
  function deliver() {
    const event = waitedSet === undefined ? undefined : waits.take(waitedSet);
    if (event !== undefined) advance(() => resume(...event));
  }

  const nextSteps = {
    [exited]() {},
    [yielded](set) {
      yielding = true;
      hostTurn ??= createTurn();
      hostTurn().then(() => {
        yielding = false;
        advance(() => resume(...(set === 0 ? undefined : waits?.take(set)) ?? noEvent));
      });
    },
    [waiting](set) {
      if (waits === undefined) throw new NetWasmHostError("The program waits for an event that this host does not have");
      waitedSet = set;
      // The set may have an event already.
      queueMicrotask(deliver);
    },
  };
  waits?.observe(deliver);

  return {
    turn() { if (!yielding) advance(run); },
    stop() {
      stopped = true;
      waitedSet = undefined;
    },
  };
}
