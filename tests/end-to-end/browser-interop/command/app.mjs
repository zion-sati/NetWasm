// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { run } from "./browser/BrowserCommand.mjs";

const result = document.querySelector("#result");
try {
  const errors = [];
  const outcome = await run({ stderr: line => errors.push(line) });
  if (outcome.completionKind !== "normal" || outcome.exitCode !== 0 || errors.length !== 0)
    throw new Error("Command failed: " + JSON.stringify({ outcome, errors }));
  if (document.querySelector("#managed").textContent !== "completed:42"
      || document.querySelector("#released").textContent !== "released")
    throw new Error("Page callback or subscription disposal failed.");
  // Code splitting: the same reports either way; a split build's deployment lists the reports piece, and only it.
  const reports = document.querySelector("#reports").textContent;
  if (reports !== "area=16;describe=report Quarterly 2026;perimeter=16;scaled=13;fail=4:report 4;boxes=10000;guard=9;made=1")
    throw new Error(`Reports gave ${reports}`);
  const split = JSON.parse(document.body.dataset.metrics).split;
  const manifest = await (await fetch("./browser/deployment.json")).json();
  const pieces = manifest.artifacts.filter(artifact => artifact.role === "lazy-piece")
    .map(artifact => artifact.relativePath);
  if (pieces.join() !== (split ? "BrowserCommand.reports.lazy.wasm" : ""))
    throw new Error(`The deployment lists the pieces ${pieces.join()} for a build that ${split ? "splits" : "does not split"}.`);
  result.textContent = "passed";
  document.body.dataset.state = "passed";
} catch (error) {
  result.textContent = describe(error);
  document.body.dataset.state = "failed";
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
