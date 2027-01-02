// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { run } from "./browser/Issue89StaticRoots.mjs";

function finish(state, text) {
  document.querySelector("#result").textContent = text;
  document.body.dataset.state = state;
}

try {
  const ready = new Promise(resolve => { globalThis.reproReady = resolve; });
  const outcome = await Promise.race([ready.then(() => "ready"), run()]);
  if (outcome !== "ready") throw new Error(`Main finished first: ${JSON.stringify(outcome)}`);
  const callback = globalThis.reproCallback;
  for (let i = 0; i < 1000; i++) callback(i);
  // The median of five timed runs of 20,000 calls, as microseconds per call.
  const runs = [];
  for (let round = 0; round < 5; round++) {
    const start = performance.now();
    for (let i = 0; i < 20_000; i++) callback(i);
    runs.push((performance.now() - start) * 1000 / 20_000);
  }
  const microseconds = runs.sort((a, b) => a - b)[2];
  if (callback(41) !== 42) throw new Error("callback returned the wrong value");
  document.body.dataset.metrics = JSON.stringify({ microsecondsPerCall: microseconds });
  finish("passed", `${microseconds.toFixed(2)} us per JS -> C# callback`);
} catch (error) {
  finish("failed", describe(error));
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
