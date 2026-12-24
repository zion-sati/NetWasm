// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { runCases } from "./cases.mjs";
import { modules } from "./given-modules.mjs";
import { openers } from "./openers.mjs";

const result = document.querySelector("#result");
try {
  const lines = [];
  let failed = false;
  for (const [host, { files, open }] of Object.entries(openers)) {
    const { problems, skipped } = await runCases({ files, modules, open, server: new URL("/http/", location.href).href });
    failed ||= problems.length !== 0;
    lines.push(...problems.map(line => `${host}: ${line}`), ...skipped.map(line => `${host}: left out: ${line}`));
  }
  result.textContent = lines.join("\n") || "passed";
  document.body.dataset.state = failed ? "failed" : "passed";
} catch (error) {
  result.textContent = describe(error);
  document.body.dataset.state = "failed";
}

// WebKit's stacks leave out the message.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
