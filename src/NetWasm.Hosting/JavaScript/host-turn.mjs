// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A turn of the host's event loop, after which the page has rendered, handled input and run its
// timers if they were due: Node.js's setImmediate, else a MessageChannel message. Some hosts
// (WebKit's workers) run every pending message before their timers, so at least once a frame the
// turn is a zero-delay timer instead, and so is the first one, before which the host may have run
// for any time without one. A timer for every turn would be clamped to 4 ms once timers
// nest, and scheduler.yield() runs its continuation ahead of the page's other tasks, so a loop of
// yields would starve the page's timers.
const timerTurnMilliseconds = 16;

export function createHostTurn(host = globalThis, now = () => performance.now()) {
  if (typeof host.setImmediate === "function") return () => new Promise(resolve => host.setImmediate(resolve));
  if (typeof host.MessageChannel === "function") {
    const channel = new host.MessageChannel();
    const turns = [];
    channel.port1.onmessage = () => turns.shift()?.();
    let timerTurnAt = -timerTurnMilliseconds;
    return () => new Promise(resolve => {
      if (now() - timerTurnAt >= timerTurnMilliseconds) {
        timerTurnAt = now();
        host.setTimeout(resolve, 0);
        return;
      }
      turns.push(resolve);
      channel.port2.postMessage(null);
    });
  }
  return () => new Promise(resolve => host.setTimeout(resolve, 0));
}
