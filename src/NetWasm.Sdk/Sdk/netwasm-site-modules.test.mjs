// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { mkdir, mkdtemp, readFile, rm, stat, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";

import { forgetWholeModules, mayAskForBuild, needsWholeModule, waitForWholeModule } from "./netwasm-site-modules.mjs";
import { wholePath } from "./netwasm-site-sources.mjs";

const module = "browser/App.wasm";
const lacking = () => new Map([[module, "a"], [`${module}.load.wasm`, "b"]]);
const whole = () => new Map([[module, "a"]]);
const exists = file => stat(file).then(() => true, () => false);

async function withSite(action) {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-modules-"));
  try {
    const site = { path: path.join(root, "site.json"), files: lacking() };
    return await action(site, wholePath(site.path));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
}

test("only a module that lacks edits is needed whole, and not by who can add them", () => {
  assert.equal(needsWholeModule(lacking(), module, new URLSearchParams("")), true);
  assert.equal(needsWholeModule(lacking(), module, new URLSearchParams("load-patch")), false);
  assert.equal(needsWholeModule(lacking(), `${module}.load.wasm`, new URLSearchParams("")), false);
  assert.equal(needsWholeModule(whole(), module, new URLSearchParams("")), false);
});

test("another site's request starts no build", () => {
  const from = site => mayAskForBuild({ host: "localhost:5080", ...site === undefined ? {} : { "sec-fetch-site": site } });
  // A program that is no browser, the site's own page, and an address the user entered.
  assert.deepEqual([undefined, "same-origin", "none"].map(from), [true, true, true]);
  assert.deepEqual(["cross-site", "same-site", ""].map(from), [false, false, false]);
});

test("a build that did not see the request is asked again, until one brings the module", async () => {
  await withSite(async (site, request) => {
    let came;
    const waiting = waitForWholeModule(site, module).then(value => { came = value; });
    const asked = async () => {
      while (!await exists(request)) await new Promise(resolve => setTimeout(resolve, 10));
      assert.equal(await readFile(request, "utf8"), module);
    };
    await asked();
    await rm(request);
    // Nothing new was built, so nothing is asked.
    await new Promise(resolve => setTimeout(resolve, 300));
    assert.equal(await exists(request), false);
    site.files = lacking();
    await asked();
    assert.equal(came, undefined);
    site.files = whole();
    await waiting;
    assert.equal(came, true);
  });
});

test("a wait ends with its request, or when no build comes", async () => {
  await withSite(async site => {
    assert.equal(await waitForWholeModule(site, module, { ended: () => true }), false);
    assert.equal(await waitForWholeModule(site, module, { wait: 150 }), false);
  });
  // A folder in the file's place.
  await withSite(async site => {
    await mkdir(wholePath(site.path));
    assert.equal(await waitForWholeModule(site, module), false);
  });
});

test("a session that starts has no request of an earlier one", async () => {
  await withSite(async (site, request) => {
    await forgetWholeModules(site.path);
    await writeFile(request, module);
    await forgetWholeModules(site.path);
    assert.equal(await exists(request), false);
  });
});
