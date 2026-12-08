// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The sample's page: the home view comes from the main module; the reports page and the settings dialog call exports
// whose code is in pieces, which the host fetches the first time they run. ?bench=1 opens each once on its own and
// writes the timings to data-metrics, for measure.mjs.

const view = document.querySelector("#view");
const log = document.querySelector("#log");
const dialog = document.querySelector("#dialog");
const started = performance.now();
const { open } = await import("./browser/SplitSample.mjs");
const app = await open();
view.innerHTML = app.RenderHome("Ada");
const firstRunMs = performance.now() - started;

// Each piece the page has fetched, with its size on the wire, from the resource timing entries.
function pieces() {
  return performance.getEntriesByType("resource")
    .filter(entry => entry.name.endsWith(".lazy.wasm"))
    .map(entry => ({ name: new URL(entry.name).pathname.split("/").pop(), bytes: entry.encodedBodySize }));
}

function report(action, milliseconds) {
  const fetched = pieces().map(piece => `${piece.name} (${piece.bytes} bytes)`).join(", ") || "nothing yet";
  log.textContent += `${action}: ${milliseconds.toFixed(1)} ms; pieces fetched so far: ${fetched}\n`;
}

report(`Home (split build: ${app.IsSplit()})`, firstRunMs);

async function timed(action, call) {
  const start = performance.now();
  const value = await call();
  report(action, performance.now() - start);
  return value;
}

document.querySelector("#home").onclick = () => { view.innerHTML = app.RenderHome("Ada"); };
document.querySelector("#reports").onclick = async () => {
  view.innerHTML = await timed("Reports page", () => app.OpenReportsPage(7));
};
// Fetch the dialog's piece while the pointer is on its button, so it is usually ready by the click.
document.querySelector("#settings").onpointerenter = () => app.Preload("settings-dialog");
document.querySelector("#settings").onclick = () => dialog.showModal();
document.querySelector("#check").onclick = async event => {
  event.preventDefault();
  const email = document.querySelector("#email").value;
  const name = document.querySelector("#name").value;
  document.querySelector("#verdict").innerHTML = await timed("Settings check", () => app.CheckSettings(email, name));
};

if (new URLSearchParams(location.search).has("bench")) {
  const metrics = { split: app.IsSplit(), firstRunMs };
  let start = performance.now();
  await app.OpenReportsPage(7);
  metrics.reportsFirstMs = performance.now() - start;
  start = performance.now();
  await app.OpenReportsPage(8);
  metrics.reportsAgainMs = performance.now() - start;
  start = performance.now();
  await app.CheckSettings("ada@example.com", "Ada Lovelace");
  metrics.settingsFirstMs = performance.now() - start;
  start = performance.now();
  await app.CheckSettings("grace@example.com", "Grace Hopper");
  metrics.settingsAgainMs = performance.now() - start;
  metrics.pieces = pieces();
  document.body.dataset.metrics = JSON.stringify(metrics);
  document.body.dataset.state = "done";
}
