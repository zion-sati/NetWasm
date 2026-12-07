// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Islands benchmark (docs/code-splitting.md, "Islands that share one base"): the page with its islands as pieces of
// one build against the page with three separately built islands, both published by publish.mjs.
//
//   node measure.mjs <one-build folder> <separate folder> [runs] [browsers] [kilobits per second]
//
// For each folder and browser it opens the page with ?bench=hidden once, no island in view, and with ?bench=visible
// the given number of times (default 15), all three islands in view, each time in a new browser context with nothing
// cached. It reports:
//
// - the bytes the page fetched, the page itself included, raw and brotli-compressed (quality 11, as a static host
//   would precompress them), with no island in view and with all three in view and used;
// - the NetWasm bases the page ran (WebAssembly memories) and their linear memory together once every island ran,
//   which is its peak, since linear memory only grows;
// - the median time from navigation to the first island interactive and to all three, and for the search island to
//   filter the table island.
//
// The browsers come from the repository's Playwright (npm ci; npx playwright install chromium firefox webkit). A
// bandwidth, in Chromium only, throttles the page's downloads as a slow connection would, with 40 ms of latency.

import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { extname, relative, resolve } from "node:path";
import { brotliCompressSync, constants } from "node:zlib";
import { chromium, firefox, webkit } from "playwright";

const [oneBuildFolder, separateFolder, runsText = "15", browsersText = "chromium", kbpsText = ""] =
  process.argv.slice(2);
if (!oneBuildFolder || !separateFolder) {
  console.error("usage: node measure.mjs <one-build folder> <separate folder> [runs] [browsers] [kilobits per second]");
  process.exit(2);
}
const runs = Number(runsText);
const engines = { chromium, firefox, webkit };
const browsers = browsersText.split(",");
const kbps = kbpsText === "" ? null : Number(kbpsText);
const types = { ".html": "text/html", ".mjs": "text/javascript", ".wasm": "application/wasm",
  ".json": "application/json" };

function fileOf(root, pathname) {
  const file = resolve(root, "." + (pathname === "/" ? "/index.html" : pathname));
  if (relative(root, file).startsWith("..")) throw new Error(`${pathname} is outside the folder`);
  return file;
}

async function serve(folder) {
  const root = resolve(folder);
  const server = createServer(async (request, response) => {
    try {
      const file = fileOf(root, decodeURIComponent(new URL(request.url, "http://localhost").pathname));
      const bytes = await readFile(file);
      response.writeHead(200, { "content-type": types[extname(file)] ?? "application/octet-stream",
        "cache-control": "no-store" });
      response.end(bytes);
    } catch {
      response.writeHead(404).end();
    }
  });
  await new Promise(done => server.listen(0, "127.0.0.1", done));
  return server;
}

// The bytes of the files a page fetched, the page itself included, each once.
async function bytes(folder, pathnames) {
  const root = resolve(folder);
  let raw = 0;
  let brotli = 0;
  for (const pathname of new Set(["/", ...pathnames])) {
    const content = await readFile(fileOf(root, pathname));
    raw += content.length;
    brotli += brotliCompressSync(content, { params: { [constants.BROTLI_PARAM_QUALITY]: 11 } }).length;
  }
  return { files: new Set(["/", ...pathnames]).size, raw, brotli };
}

const median = values => [...values].sort((a, b) => a - b)[Math.floor(values.length / 2)];

async function open(browser, port, bench) {
  const context = await browser.newContext();
  try {
    const page = await context.newPage();
    if (kbps !== null && browser.browserType() === chromium) {
      const session = await context.newCDPSession(page);
      const bytesPerSecond = kbps * 1000 / 8;
      await session.send("Network.emulateNetworkConditions", { offline: false, latency: 40,
        downloadThroughput: bytesPerSecond, uploadThroughput: bytesPerSecond });
    }
    await page.goto(`http://127.0.0.1:${port}/?bench=${bench}`);
    await page.waitForFunction(() => document.body.dataset.state === "done", null, { timeout: 180_000 });
    return JSON.parse(await page.locator("body").getAttribute("data-metrics"));
  } finally {
    await context.close();
  }
}

async function measure(folder, engine) {
  const server = await serve(folder);
  const browser = await engine.launch({ headless: true });
  try {
    const port = server.address().port;
    const hidden = await open(browser, port, "hidden");
    const samples = [];
    for (let run = 0; run < runs; run++) samples.push(await open(browser, port, "visible"));
    const last = samples.at(-1);
    return {
      kind: last.kind,
      beforeAnyIsland: await bytes(folder, hidden.fetched),
      allIslands: await bytes(folder, last.fetched),
      bases: last.memories,
      instances: last.instances,
      peakMemoryBytes: Math.max(...samples.map(sample => sample.memoryBytes)),
      firstIslandMs: Number(median(samples.map(sample => sample.firstIslandMs)).toFixed(1)),
      allIslandsMs: Number(median(samples.map(sample => sample.allIslandsMs)).toFixed(1)),
      filterMs: Number(median(samples.map(sample => sample.filterMs)).toFixed(1)),
      tableFilter: last.tableFilter,
      searchSummary: last.searchSummary,
    };
  } finally {
    await browser.close();
    await new Promise(done => server.close(done));
  }
}

const result = { runs, kbps, browsers: {} };
for (const name of browsers) {
  result.browsers[name] = {
    oneBuild: await measure(oneBuildFolder, engines[name]),
    separate: await measure(separateFolder, engines[name]),
  };
}
console.log(JSON.stringify(result, null, 2));
