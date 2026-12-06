// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Code splitting end to end: the split and unsplit variants give the same results, and a split build fetches each
// piece only when the program first uses it, once. data-metrics carries what run-browser.mjs checks and the timing
// benchmark reads.

const result = document.querySelector("#result");
const metrics = {};

function check(condition, label) {
  if (!condition) throw new Error(label);
}

// The pieces the page has fetched so far, by name, from the resource timing entries.
function fetched() {
  return performance.getEntriesByType("resource")
    .map(entry => /\.([a-z0-9-]+)\.lazy\.wasm$/u.exec(new URL(entry.name).pathname)?.[1])
    .filter(name => name !== undefined);
}

const expectedReports = (made, scaled) =>
  `area=16;describe=report Quarterly 2026;perimeter=16;scaled=${scaled};fail=4:report 4;boxes=10000;guard=9;made=${made}`;

try {
  performance.setResourceTimingBufferSize(1000);
  const manifest = await (await fetch("./browser/deployment.json")).json();
  const pieces = manifest.artifacts.filter(artifact => artifact.role === "lazy-piece")
    .map(artifact => artifact.relativePath).sort();
  document.body.dataset.testCase = "open";
  const start = performance.now();
  const { open } = await import("./browser/BrowserSplit.mjs");
  const app = await open();
  check(app.MainWork(10) === 135, "Main-module work gave the wrong result.");
  metrics.timeToFirstRunMs = performance.now() - start;
  metrics.split = app.IsSplit();
  metrics.pieces = pieces;
  check(metrics.split === (pieces.length > 0), "LazyModule.IsSplit disagrees with the deployment's pieces.");
  if (metrics.split) {
    check(pieces.join() === "BrowserSplit.editor.lazy.wasm,BrowserSplit.reports.lazy.wasm",
      `The deployment lists the wrong pieces: ${pieces.join()}`);
  }
  metrics.fetchedBeforeFirstUse = fetched();
  check(metrics.fetchedBeforeFirstUse.length === 0, "A piece was fetched before its first use.");

  document.body.dataset.testCase = "reports";
  const reportsStart = performance.now();
  const first = await app.OpenReports(4);
  metrics.firstReportsMs = performance.now() - reportsStart;
  check(first === expectedReports(1, 13), `Reports gave ${first}`);
  metrics.fetchedAfterReports = fetched();
  check(metrics.fetchedAfterReports.join() === (metrics.split ? "reports" : ""),
    `Opening reports fetched ${metrics.fetchedAfterReports.join()}`);
  const secondStart = performance.now();
  const second = await app.OpenReports(4);
  metrics.secondReportsMs = performance.now() - secondStart;
  check(second === expectedReports(2, 14), `Reports gave ${second} the second time`);

  document.body.dataset.testCase = "editor";
  // Two loads at once share one fetch.
  const [one, two] = await Promise.all([app.OpenEditor("hello world hello"), app.OpenEditor("again")]);
  check(one === 217 && two === 305, `Editor gave ${one} and ${two}`);
  await app.Preload("editor");
  metrics.fetchedAfterEditor = fetched();
  check(metrics.fetchedAfterEditor.join() === (metrics.split ? "reports,editor" : ""),
    `Opening the editor fetched ${metrics.fetchedAfterEditor.join()}`);

  result.textContent = "passed";
  document.body.dataset.metrics = JSON.stringify(metrics);
  document.body.dataset.state = "passed";
} catch (error) {
  result.textContent = describe(error);
  document.body.dataset.metrics = JSON.stringify(metrics);
  document.body.dataset.state = "failed";
}

// The error's message and stack: WebKit's and Firefox's stacks leave out the message, which V8's starts with.
function describe(error) {
  const text = String(error);
  return error?.stack?.startsWith(text) ? error.stack : [text, error?.stack].filter(Boolean).join("\n");
}
