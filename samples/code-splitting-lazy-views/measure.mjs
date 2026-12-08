// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Size and timing benchmark for code splitting's lazy views (docs/code-splitting.md#lazy-views-in-a-single-page-app).
// Takes the sample published twice, with and without NetWasmCodeSplitting:
//
//   node measure.mjs <split publish folder> <unsplit publish folder> [runs] [browsers] [kilobits per second]
//
// It prints the main module's and each piece's bytes, raw and brotli-compressed (quality 11, as a static host would
// precompress them), then serves each folder and opens the page with ?bench=1 in each browser (default chromium) the
// given number of times (default 15), reporting the median time to first run and the time to open the reports page
// and the settings dialog the first time and again. The browsers come from the repository's Playwright
// (npm ci; npx playwright install chromium firefox webkit). A bandwidth, in Chromium only, throttles the page's
// downloads as a slow connection would (with 40 ms of latency); without one the files come from localhost at once.

import { createServer } from "node:http";
import { readFile, readdir } from "node:fs/promises";
import { extname, join, relative, resolve } from "node:path";
import { brotliCompressSync, constants } from "node:zlib";
import { chromium, firefox, webkit } from "playwright";

const [splitFolder, unsplitFolder, runsText = "15", browsersText = "chromium", kbpsText = ""] = process.argv.slice(2);
if (!splitFolder || !unsplitFolder) {
  console.error("usage: node measure.mjs <split publish folder> <unsplit publish folder> [runs] [browsers]");
  process.exit(2);
}
const runs = Number(runsText);
const engines = { chromium, firefox, webkit };
const browsers = browsersText.split(",");
const kbps = kbpsText === "" ? null : Number(kbpsText);

async function sizes(folder) {
  const browser = join(folder, "browser");
  const rows = [];
  for (const name of (await readdir(browser)).filter(file => file.endsWith(".wasm")).sort()) {
    const bytes = await readFile(join(browser, name));
    const brotli = brotliCompressSync(bytes, { params: { [constants.BROTLI_PARAM_QUALITY]: 11 } }).length;
    rows.push({ name, raw: bytes.length, brotli });
  }
  return rows;
}

const types = { ".html": "text/html", ".mjs": "text/javascript", ".wasm": "application/wasm", ".json": "application/json" };

async function serve(folder) {
  const root = resolve(folder);
  const server = createServer(async (request, response) => {
    try {
      const pathname = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
      const file = resolve(root, "." + (pathname === "/" ? "/index.html" : pathname));
      if (relative(root, file).startsWith("..")) throw new Error("outside");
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

const median = values => [...values].sort((a, b) => a - b)[Math.floor(values.length / 2)];

async function time(folder, engine) {
  const server = await serve(folder);
  const browser = await engine.launch({ headless: true });
  const samples = [];
  try {
    for (let run = 0; run < runs; run++) {
      // A new context each run, so nothing is cached between runs.
      const context = await browser.newContext();
      const page = await context.newPage();
      if (kbps !== null && engine === chromium) {
        const session = await context.newCDPSession(page);
        const bytesPerSecond = kbps * 1000 / 8;
        await session.send("Network.emulateNetworkConditions", { offline: false, latency: 40,
          downloadThroughput: bytesPerSecond, uploadThroughput: bytesPerSecond });
      }
      await page.goto(`http://127.0.0.1:${server.address().port}/?bench=1`);
      await page.waitForFunction(() => document.body.dataset.state === "done", null, { timeout: 120_000 });
      samples.push(JSON.parse(await page.locator("body").getAttribute("data-metrics")));
      await context.close();
    }
  } finally {
    await browser.close();
    await new Promise(done => server.close(done));
  }
  const keys = ["firstRunMs", "reportsFirstMs", "reportsAgainMs", "settingsFirstMs", "settingsAgainMs"];
  return Object.fromEntries(keys.map(key => [key, Number(median(samples.map(sample => sample[key])).toFixed(1))]));
}

const result = { runs, kbps, sizes: { split: await sizes(splitFolder), unsplit: await sizes(unsplitFolder) }, timings: {} };
for (const name of browsers) {
  result.timings[name] = { split: await time(splitFolder, engines[name]), unsplit: await time(unsplitFolder, engines[name]) };
}
console.log(JSON.stringify(result, null, 2));
