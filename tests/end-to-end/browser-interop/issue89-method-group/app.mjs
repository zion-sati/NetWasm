// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { run } from "./browser/Issue89MethodGroup.mjs";

function finish(state, text) {
  document.querySelector("#result").textContent = text;
  document.body.dataset.state = state;
}

try {
  const outcome = await run();
  if (outcome.exitCode !== 0 || globalThis.reproReported !== "value of x") {
    throw new Error(`Unexpected outcome ${JSON.stringify(outcome)} reporting ${globalThis.reproReported}`);
  }
  finish("passed", "passed");
} catch (error) {
  finish("failed", describe(error));
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
