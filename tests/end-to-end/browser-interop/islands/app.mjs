// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The islands sample's C# on a page whose islands mount when they scroll into view (docs/code-splitting.md, "Islands
// that share one base"). Built split, each island's piece is fetched only once its island is visible; the search
// island's filter reaches the table island through the main module's state; and the islands give what they give
// built unsplit, which run-browser.mjs runs as the other variant and which fetches no piece.

const result = document.querySelector("#result");
const metrics = {};

function check(condition, label) {
  if (!condition) throw new Error(label);
}

function fetched() {
  return performance.getEntriesByType("resource")
    .map(entry => /\.([a-z0-9-]+)\.lazy\.wasm$/u.exec(new URL(entry.name).pathname)?.[1])
    .filter(name => name !== undefined);
}

try {
  performance.setResourceTimingBufferSize(1000);
  const { open } = await import("./browser/BrowserIslands.mjs");
  const app = await open();
  metrics.split = app.IsSplit();
  const manifest = await (await fetch("./browser/deployment.json")).json();
  const pieces = manifest.artifacts.filter(artifact => artifact.role === "lazy-piece")
    .map(artifact => artifact.relativePath).sort();
  check(pieces.join() === (metrics.split
    ? "BrowserIslands.island-form.lazy.wasm,BrowserIslands.island-search.lazy.wasm,BrowserIslands.island-table.lazy.wasm"
    : ""), `The deployment lists the wrong pieces: ${pieces.join()}`);

  // Mount each island when it scrolls into view, as the sample does.
  const mounted = {};
  const mounts = { table: id => app.MountTable(id), search: id => app.MountSearch(id), form: id => app.MountForm(id) };
  const observer = new IntersectionObserver(entries => {
    for (const entry of entries.filter(item => item.isIntersecting)) {
      observer.unobserve(entry.target);
      const island = entry.target.dataset.island;
      mounted[island] = mounts[island](entry.target.id).then(html => { entry.target.innerHTML = html; });
    }
  });
  const islands = [...document.querySelectorAll("[data-island]")];
  for (const element of islands) observer.observe(element);
  async function show(island) {
    document.querySelector(`#island-${island}`).scrollIntoView();
    for (let frame = 0; mounted[island] === undefined; frame++) {
      check(frame < 600, `The ${island} island did not mount once in view.`);
      await new Promise(done => requestAnimationFrame(done));
    }
    await mounted[island];
  }

  document.body.dataset.testCase = "before";
  await new Promise(done => setTimeout(done, 200));
  check(Object.keys(mounted).length === 0, "An island mounted before it was in view.");
  metrics.fetchedBefore = fetched();
  check(metrics.fetchedBefore.length === 0, "A piece was fetched before its island was in view.");

  document.body.dataset.testCase = "search";
  await show("search");
  metrics.fetchedAfterSearch = fetched();
  check(metrics.fetchedAfterSearch.join() === (metrics.split ? "island-search" : ""),
    `Showing the search island fetched ${metrics.fetchedAfterSearch.join()}`);
  check(/^240 of 240 products$/u.test(document.querySelector("#island-search-results p").textContent),
    "The search island did not list the catalog.");

  document.body.dataset.testCase = "table";
  await show("table");
  metrics.fetchedAfterTable = fetched();
  check(metrics.fetchedAfterTable.join() === (metrics.split ? "island-search,island-table" : ""),
    `Showing the table island fetched ${metrics.fetchedAfterTable.join()}`);
  check(document.querySelector("#island-table-body .filter").textContent === "All products",
    "The table island did not start unfiltered.");

  document.body.dataset.testCase = "shared-state";
  // The search island sets the filter in C#; the table island reads it there, with nothing passed between them.
  const results = await app.Search("steel");
  document.querySelector("#island-search-results").innerHTML = results;
  check(app.CurrentFilter() === "steel", "The main module does not see the search island's filter.");
  document.querySelector("#island-table-body").innerHTML = await app.RefreshTable();
  metrics.tableFilter = document.querySelector("#island-table-body .filter").textContent;
  check(metrics.tableFilter === "Products matching “steel”", `The table island shows ${metrics.tableFilter}`);
  metrics.searchSummary = document.querySelector("#island-search-results p").textContent;
  const matching = Number(/^(\d+) of 240 products$/u.exec(metrics.searchSummary)?.[1]);
  const tableCount = [...document.querySelectorAll("#island-table-body tr td:nth-child(2)")]
    .reduce((total, cell) => total + Number(cell.textContent), 0);
  check(matching > 0 && matching === tableCount,
    `The search island found ${matching} products and the table island counts ${tableCount}.`);

  document.body.dataset.testCase = "form";
  await show("form");
  metrics.fetchedAfterForm = fetched();
  check(metrics.fetchedAfterForm.join() === (metrics.split ? "island-search,island-table,island-form" : ""),
    `Showing the form island fetched ${metrics.fetchedAfterForm.join()}`);
  metrics.refused = await app.SubmitOrder("ada", "999", "0");
  check(metrics.refused === "Not ordered: the email address is not valid; there is no product with that number; " +
    "give a quantity of at least 1.", `The form island gave ${metrics.refused}`);
  metrics.ordered = await app.SubmitOrder("Ada@Example.com", "12", "1");
  check(/^(Ordered 1 × .+ for \d+\.\d\d, confirmation to ada@example\.com\.|Not ordered: only 0 in stock\.)$/u
    .test(metrics.ordered), `The form island gave ${metrics.ordered}`);

  result.textContent = "passed";
  document.body.dataset.metrics = JSON.stringify(metrics);
  document.body.dataset.state = "passed";
} catch (error) {
  result.textContent = String(error?.stack ?? error);
  document.body.dataset.metrics = JSON.stringify(metrics);
  document.body.dataset.state = "failed";
}
