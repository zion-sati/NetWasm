// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Mounts each island of the server-rendered page when it scrolls into view, or sooner when the pointer moves over it.
// islands-host.mjs is the build's: the islands as pieces of one build, or as three separate builds (publish.mjs).
// ?bench=visible shows every island on the first screen and writes, once all three run and the search island has
// filtered the table island, the timings, the files fetched and the WebAssembly memory to data-metrics for
// measure.mjs. ?bench=hidden writes the files fetched while no island is in view.

import { createIslandsHost } from "./islands-host.mjs";

const bench = new URLSearchParams(location.search).get("bench");
if (bench === "visible") document.body.classList.add("compact");
const host = createIslandsHost();
const log = document.querySelector("#log");
const mounted = {};
const mounting = {};

function fetched() {
  return performance.getEntriesByType("resource").map(entry => new URL(entry.name).pathname);
}

function report(text) {
  log.textContent += `${(performance.now() / 1000).toFixed(3)} s  ${text}\n`;
}

// The islands' markup comes from C#, which encodes every value it puts in it (Html.Encode).
function mount(element) {
  const island = element.dataset.island;
  return mounting[island] ??= (async () => {
    const start = performance.now();
    element.innerHTML = await host.mount(island, element.id);
    wire(island, element);
    element.dataset.state = "ready";
    mounted[island] = performance.now();
    report(`${island} island interactive in ${(mounted[island] - start).toFixed(1)} ms`);
  })();
}

function wire(island, element) {
  if (island === "search") {
    const input = element.querySelector(`#${element.id}-query`);
    let pending = 0;
    input.addEventListener("input", () => {
      clearTimeout(pending);
      pending = setTimeout(() => search(input.value), 120);
    });
  } else if (island === "form") {
    element.querySelector("form").addEventListener("submit", async event => {
      event.preventDefault();
      const form = new FormData(event.target);
      element.querySelector(`#${element.id}-verdict`).innerHTML =
        await host.submit(form.get("email"), form.get("product"), form.get("quantity"));
    });
  }
}

// The search island filters the table island: through C# state with one build, through the page with separate ones.
async function search(query) {
  const { results, table } = await host.search(query);
  document.querySelector("#island-search-results").innerHTML = results;
  if (table !== null) document.querySelector("#island-table-body").innerHTML = table;
}

const islands = [...document.querySelectorAll("[data-island]")];
const observer = new IntersectionObserver(entries => {
  for (const entry of entries.filter(item => item.isIntersecting)) {
    observer.unobserve(entry.target);
    mount(entry.target);
  }
});
for (const element of islands) {
  observer.observe(element);
  element.addEventListener("pointerenter", () => host.preload(element.dataset.island), { once: true });
}
report("page ready; no island in view has run yet");

if (bench === "hidden") {
  // Nothing is in view; whatever the page fetched by now, it fetched before any island was needed.
  await new Promise(done => setTimeout(done, 1500));
  document.body.dataset.metrics = JSON.stringify({ fetched: fetched(),
    islandsMounted: Object.keys(mounted).length });
  document.body.dataset.state = "done";
} else if (bench === "visible") {
  await Promise.all(islands.map(mount));
  const times = Object.values(mounted);
  const metrics = { firstIslandMs: Math.min(...times), allIslandsMs: Math.max(...times) };
  const start = performance.now();
  await search("steel");
  metrics.filterMs = performance.now() - start;
  metrics.tableFilter = document.querySelector("#island-table-body .filter").textContent;
  metrics.searchSummary = document.querySelector("#island-search-results p").textContent;
  metrics.kind = await host.kind();
  metrics.fetched = fetched();
  metrics.instances = globalThis.netwasmBenchProbe.instances();
  metrics.memories = globalThis.netwasmBenchProbe.memories();
  metrics.memoryBytes = globalThis.netwasmBenchProbe.memoryBytes();
  document.body.dataset.metrics = JSON.stringify(metrics);
  document.body.dataset.state = "done";
}
