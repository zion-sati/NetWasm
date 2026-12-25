// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { run } from "./browser/Issue89Finalization.mjs";

function finish(state, text) {
  document.querySelector("#result").textContent = text;
  document.body.dataset.state = state;
}

try {
  const layout = await (await fetch("./browser/runtime-layout.json")).json();
  if (!layout.runtimeFeatures.includes("finalization")) {
    throw new Error(`The fixture no longer reaches finalization: ${layout.runtimeFeatures}`);
  }
  const ready = new Promise(resolve => { globalThis.reproReady = resolve; });
  const outcome = await Promise.race([ready.then(() => "ready"), run()]);
  if (outcome !== "ready") throw new Error(`Main finished first: ${JSON.stringify(outcome)}`);
  const doubled = globalThis.reproCallback(21);
  if (doubled !== 42) throw new Error(`callback(21) = ${doubled}`);
  finish("passed", `callback(21) = ${doubled}`);
} catch (error) {
  finish("failed", describe(error));
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
