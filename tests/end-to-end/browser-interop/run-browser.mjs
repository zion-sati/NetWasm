// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { createServer } from "node:http";
import { writeFileSync } from "node:fs";
import { readdir, readFile } from "node:fs/promises";
import { extname, relative, resolve, sep } from "node:path";
import { chromium, firefox, webkit } from "playwright";
import { createHttpCaseServer, isHttpCase } from "./behavior/http-server.mjs";

const [directory, kind, output, profile] = process.argv.slice(2);
const kinds = ["command", "command-runs", "worker", "wit", "page", "hosts", "behavior", "timezone",
  "issue89-method-group", "issue89-finalization", "issue89-static-roots", "split", "islands", "shim"];
assert.ok(directory && kinds.includes(kind) && output,
  `usage: run-browser.mjs <publish-directory> <${kinds.join("|")}> <result.json>`);
// The fixtures are served under the strict policy the docs recommend for their kind of app, so a host change that needs
// more fails here. A component's page and worker import the modules they checked from blob: URLs.
const generatedHost = ["command", "command-runs", "page", "worker", "hosts", "behavior", "split", "islands", "shim"].includes(kind);
const contentSecurityPolicy = `default-src 'self'; script-src 'self' ${generatedHost ? "" : "blob: "}'wasm-unsafe-eval'`;
// Issue #139: the generated hosts work outside a secure context, where
// browsers have no crypto.subtle. These kinds load as http://netwasm.test/
// through a proxy to the server, which is not a secure context; the others'
// pages hash the deployment manifest with crypto.subtle themselves.
const insecure = ["command", "command-runs", "page", "worker", "wit", "hosts", "behavior", "timezone", "split", "islands", "shim"].includes(kind);
const root = resolve(directory);
const types = { ".html": "text/html", ".mjs": "text/javascript", ".js": "text/javascript",
  ".wasm": "application/wasm", ".json": "application/json", ".css": "text/css" };
// The browsers run side by side, each with a server of its own, so that what one asks for never counts as another's.
// entry.requests: every path the server sent, page and workers alike (#390: a page requested its type-symbols file a
// second time after startup had already fetched it). entry.pieceRequests: each lazily loaded piece, in order; counted
// here, not from the page's requests, so that a worker's fetches count in every browser.
async function serve(entry) {
  const answerHttpCase = createHttpCaseServer();
  const server = createServer(async (request, response) => {
    try {
      if (isHttpCase(request.url)) return await answerHttpCase(request, response);
      let pathname = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
      entry.requests.push(pathname);
      const piece = /\.([a-z0-9-]+)\.lazy\.wasm$/u.exec(pathname)?.[1];
      if (piece !== undefined) entry.pieceRequests.push(piece);
      // /tampered/ serves a copy of the deployment whose time zone sidecar is altered, and /absent/ one that lists its
      // type-symbols file but does not serve it (#390).
      const tampered = pathname.startsWith("/tampered/");
      if (tampered) pathname = pathname.slice("/tampered".length);
      const absent = pathname.startsWith("/absent/");
      if (absent) pathname = pathname.slice("/absent".length);
      const file = resolve(root, "." + (pathname === "/" ? "/index.html" : pathname));
      assert.ok(!relative(root, file).startsWith(".."));
      if (absent && file.endsWith(".type-symbols")) throw new Error("not served");
      const bytes = await readFile(file);
      if (tampered && file.endsWith(".tz-info")) bytes[bytes.length - 1] ^= 0xff;
      const headers = { "content-type": types[extname(file)] ?? "application/octet-stream",
        "cache-control": "no-store",
        // On every file, as a worker has the policy of its own script.
        "content-security-policy": contentSecurityPolicy };
      response.writeHead(200, headers);
      response.end(bytes);
    } catch {
      response.writeHead(404).end();
    }
  });
  // A slow runner (Debug on Windows Arm64) can wait more than Node's 5 s keep-alive between a page's
  // requests; a browser reusing the connection the server just closed reported
  // ERR_PROXY_CONNECTION_FAILED through the proxy. Idle connections stay open for the whole run.
  server.keepAliveTimeout = 600_000;
  server.headersTimeout = 601_000;
  await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
  return server;
}
// Each deployment the published folder holds, by the served path of its manifest, with the served paths of the
// artifacts it lists; each again under /tampered/ and /absent/, where the server serves the timezone fixture's altered
// copy and its copy without the type-symbols file.
const deployments = [];
for (const file of await readdir(root, { recursive: true })) {
  if (!file.endsWith("deployment.json")) continue;
  const manifestPath = `/${file.split(sep).join("/")}`;
  const directory = manifestPath.slice(0, manifestPath.lastIndexOf("/") + 1);
  const manifest = JSON.parse(await readFile(resolve(root, file), "utf8"));
  const artifacts = (manifest.artifacts ?? [])
    .map(artifact => ({ ...artifact, path: `${directory}${artifact.relativePath}` }));
  // <App>.mjs, or a worker's client, gives a host the build generated its files, the program among them.
  const folder = resolve(root, file, "..");
  const modules = (await readdir(folder)).filter(name => name.endsWith(".mjs"));
  const generated = (await Promise.all(modules.map(name => readFile(resolve(folder, name), "utf8"))))
    .some(text => /kind:\s?["`]program["`]/u.test(text));
  for (const prefix of ["", "/tampered", "/absent"]) {
    deployments.push({ generated, manifestPath: `${prefix}${manifestPath}`,
      artifacts: artifacts.map(artifact => ({ ...artifact, path: `${prefix}${artifact.path}` })) });
  }
}
const listedTypeSymbols = deployments
  .filter(deployment => !["/tampered/", "/absent/"].some(prefix => deployment.manifestPath.startsWith(prefix)))
  .flatMap(deployment => deployment.artifacts)
  .filter(artifact => ["type-symbols", "type-names"].includes(artifact.role)).map(artifact => artifact.path);
// The files a fixture's own page script fetches (some hash the deployment manifest), each once beside the host's.
const fixtureFetches = [...(await readFile(resolve(root, "app.mjs"), "utf8").catch(() => ""))
  .matchAll(/fetch\("\.(\/[^"]+)"\)/gu)].map(match => match[1]);
const engines = { chromium, firefox, webkit };
// A browser or a server that never ends would hold the job until its own limit, with nothing said about which one.
async function ends(what, ending) {
  let timer;
  const late = new Promise((_, reject) => {
    timer = setTimeout(() => reject(new Error(`${what} did not end within 60 s`)), 60_000);
  });
  try {
    await Promise.race([ending, late]);
  } finally {
    clearTimeout(timer);
  }
}
// Failed requests and worker output say which file a "Failed to load resource" error means and what a worker
// reported when a page stops waiting for it.
const results = Object.keys(engines).map(browser => ({ browser, passed: false, pageErrors: [], consoleErrors: [],
  failedRequests: [], workerMessages: [], pieceRequests: [], requests: [] }));
async function run(name, engine, entry) {
  const server = await serve(entry);
  try {
    const address = `http://127.0.0.1:${server.address().port}/`;
    const browser = await engine.launch({ headless: true, ...(insecure ? { proxy: { server: address } } : {}) });
    let page;
    try {
      page = await browser.newPage();
      // A hang guard, not a deadline: WebKit runs emulated on Windows Arm64
      // runners, where a Debug cell can take longer than Playwright's 30 s.
      page.setDefaultTimeout(180_000);
      page.on("pageerror", error => entry.pageErrors.push(String(error)));
      page.on("console", message => {
        if (message.type() !== "error") return;
        // The browser logs the 404 of the type-symbols file the /absent/ copy withholds on purpose.
        const url = message.location()?.url ?? "";
        if (/\/absent\/.+\.type-symbols$/u.test(url)) return;
        // And the request a behavior case lets the server break off.
        if (URL.canParse(url) && isHttpCase(url)) return;
        entry.consoleErrors.push(message.text());
      });
      page.on("response", response => {
        if (response.status() >= 400) entry.failedRequests.push(`${response.status()} ${response.url()}`);
      });
      page.on("requestfailed", request => entry.failedRequests.push(
        `failed ${request.url()}: ${request.failure()?.errorText ?? "unknown"}`));
      page.on("worker", worker => {
        entry.workerMessages.push(`started ${worker.url()}`);
        worker.on("close", () => entry.workerMessages.push(`closed ${worker.url()}`));
        worker.on("console", message => entry.workerMessages.push(`${message.type()}: ${message.text()}`));
      });
      entry.stage = "navigation";
      // Playwright's WebKit for macOS starts the behavior app in 9 s, where every other browser takes well under one, and
      // the fixture starts it for each case. WebKit runs them all on Linux and Windows.
      const engineCases = kind === "behavior" && name === "webkit" && process.platform === "darwin" ? "&engine-cases" : "";
      await page.goto(`${insecure ? "http://netwasm.test/" : address}?profile=${encodeURIComponent(profile ?? "")}${engineCases}`,
        { waitUntil: "domcontentloaded" });
      entry.secureContext = await page.evaluate(() => globalThis.isSecureContext);
      assert.equal(entry.secureContext, !insecure, `${kind}/${name} loaded in the wrong kind of context`);
      if (kind === "command") {
        entry.stage = "command-readiness";
        await page.waitForFunction(() => document.querySelector("#managed").textContent === "ready"
          || document.body.dataset.state === "failed");
        entry.stage = "callback";
        if (await page.locator("body").getAttribute("data-state") !== "failed")
          await page.locator("#deliver").click();
      }
      entry.stage = "completion";
      // The behavior page shows each case as it starts, so there the guard is for one case.
      for (let shown = ""; shown !== true;) {
        shown = await (await page.waitForFunction(([last, watched]) => {
          const text = document.querySelector("#result")?.textContent;
          return ["passed", "failed"].includes(document.body.dataset.state) || (watched && text !== last && text);
        }, [shown, kind === "behavior"])).jsonValue();
      }
      entry.state = await page.locator("body").getAttribute("data-state");
      entry.testCase = await page.locator("body").getAttribute("data-test-case");
      entry.result = await page.locator("#result").textContent();
      const metrics = await page.locator("body").getAttribute("data-metrics");
      if (metrics !== null) entry.metrics = JSON.parse(metrics);
      entry.passed = entry.state === "passed" && entry.pageErrors.length === 0
        && entry.consoleErrors.length === 0;
      // The server sent each piece once, in the order the program first used them (each island's as it scrolled
      // into view), and none without splitting.
      const pieces = { split: ["reports", "editor"], islands: ["island-search", "island-table", "island-form"],
        command: ["reports"], worker: ["reports"] }[kind];
      if (pieces !== undefined) {
        assert.deepEqual(entry.pieceRequests, entry.metrics?.split ? pieces : [],
          `${kind}/${name} requested the wrong pieces`);
      }
      // A startup reads each data file its deployment lists once (#390: the loader and the sidecar mount each read
      // the type-symbols file). A fixture may start its program several times, and each startup begins by reading
      // the deployment manifest, so the requests under a deployment are cut at each manifest read and no listed data
      // file may appear twice between two of them. JavaScript modules are left out: each realm (the page, a worker)
      // loads its own. The files a fixture's page script fetches itself are not the host's.
      const hostRequests = [...entry.requests];
      for (const path of fixtureFetches) {
        const at = hostRequests.indexOf(path);
        if (at >= 0) hostRequests.splice(at, 1);
      }
      for (const deployment of deployments) {
        const listed = new Set(deployment.artifacts.map(artifact => artifact.path)
          .filter(path => !path.endsWith(".mjs") && !path.endsWith(".js")));
        // A host the build generated for the program never reads the manifest. Each startup reads the program, so no
        // other file may be read more often than that.
        if (deployment.generated) {
          const reads = path => hostRequests.filter(request => request === path).length;
          const program = deployment.artifacts.find(artifact => artifact.role === "application")?.path;
          for (const path of [deployment.manifestPath, ...listed]) {
            assert.ok(reads(path) <= reads(program), `${kind}/${name} read ${path} more often than ${program}`);
          }
          continue;
        }
        let startup = new Set();
        for (const path of hostRequests) {
          if (path === deployment.manifestPath) startup = new Set();
          else if (listed.has(path)) {
            assert.ok(!startup.has(path), `${kind}/${name} read ${path} twice in one startup`);
            startup.add(path);
          }
        }
      }
      const typeSymbolRequests = hostRequests.filter(path => /\.type-(?:symbols|names\.json)$/u.test(path));
      // A deployment that lists no type-symbols file (NetWasmTypeNames=None) has none requested, and one that lists
      // it has it read at startup.
      if (listedTypeSymbols.length === 0) {
        assert.deepEqual(typeSymbolRequests, [], `${kind}/${name} requested type-symbols its deployment does not list`);
      } else {
        assert.ok(typeSymbolRequests.length > 0, `${kind}/${name} never read the type-symbols file its deployment lists`);
      }
      assert.equal(entry.passed, true, `${kind}/${name} failed; inspect the local result`);
      if (kind === "worker") {
        entry.stage = "a file in place";
        await page.goto(`${address}in-place.html`, { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => ["passed", "failed"].includes(document.body.dataset.state));
        entry.inPlace = await page.locator("#result").textContent();
        entry.passed = await page.locator("body").getAttribute("data-state") === "passed";
        assert.equal(entry.passed, true, `${kind}/${name} could not use a file in place: ${entry.inPlace}`);
      }
    } catch (error) {
      entry.runnerError = String(error);
      if (page && !page.isClosed()) {
        entry.snapshot = await page.evaluate(() => ({
          state: document.body.dataset.state ?? null,
          managed: document.querySelector("#managed")?.textContent ?? null,
          released: document.querySelector("#released")?.textContent ?? null,
          result: document.querySelector("#result")?.textContent ?? null,
        })).catch(() => null);
      }
      throw error;
    } finally {
      try {
        await ends(`${kind}/${name}: the browser`, browser.close());
      } catch (error) {
        entry.passed = false;
        entry.closeError = String(error);
        throw error;
      } finally {
        // In one step, as the browsers finish in any order.
        writeFileSync(output, JSON.stringify({ kind, results, passed: results.every(x => x.passed) }, null, 2));
      }
    }
  } finally {
    // The browser is gone, so what is still connected waits for nobody.
    const closed = new Promise(resolve => server.close(resolve));
    server.closeAllConnections();
    await ends(`${kind}/${name}: the server`, closed);
  }
}
const runs = await Promise.allSettled(results.map(entry => run(entry.browser, engines[entry.browser], entry)));
const failures = runs.filter(({ status }) => status === "rejected").map(({ reason }) => reason);
// Said and left at once: a browser that did not end keeps the process alive.
if (failures.length > 0) {
  for (const failure of failures) console.error(failure);
  process.exit(1);
}
