// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Waits for the promise of the app's own wasi:clocks/monotonic-clock waitFor. A program that stops waiting leaves the
// promise to itself, whatever becomes of it.

import { servedFailure } from "./host-served-functions.mjs";

export const serveWait = (host, subtasks, call) => nanoseconds => {
  const waiting = Promise.resolve(call(BigInt.asUintN(64, nanoseconds)));
  return subtasks.start(complete => {
    let stopped = false;
    waiting.then(() => complete(), cause => {
      if (stopped) return;
      host.fail(servedFailure("wasi:clocks/monotonic-clock waitFor", cause));
    });
    return () => { stopped = true; };
  });
};
