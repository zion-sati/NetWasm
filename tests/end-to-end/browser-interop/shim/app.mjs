// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { open } from "./browser/ShimApp.mjs";
import { runCases } from "./cases.mjs";

const result = document.querySelector("#result");
try {
  const problems = await runCases(open, new URL("/http/", location.href).href);
  result.textContent = problems.join("\n") || "passed";
  document.body.dataset.state = problems.length === 0 ? "passed" : "failed";
} catch (error) {
  result.textContent = describe(error);
  document.body.dataset.state = "failed";
}

// WebKit's stacks leave out the message.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
