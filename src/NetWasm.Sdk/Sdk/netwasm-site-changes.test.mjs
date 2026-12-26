// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { mkdtemp, rm, utimes, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";

import { haveChanged, readContents } from "./netwasm-site-changes.mjs";

// Whether a build that writes `edits` over a site changes it.
async function edited(edits, remap = files => files) {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-site-"));
  try {
    const names = ["index.html", "app.wasm"];
    const files = new Map(names.map(name => [name, path.join(root, name)]));
    for (const file of files.values()) await writeFile(file, "first");
    const before = await readContents(files);
    for (const [name, text] of Object.entries(edits)) await writeFile(path.join(root, name), text);
    return haveChanged(before, await readContents(remap(files), before));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
}

test("a build changes a site by its files' contents and paths", async () => {
  assert.equal(await edited({}), false);
  assert.equal(await edited({ "app.wasm": "first", "other.txt": "not of the site" }), false);
  assert.equal(await edited({ "app.wasm": "edited" }), true);
  assert.equal(await edited({}, files => new Map([...files].slice(1))), true);
  assert.equal(await edited({}, files => new Map([...files, ["new.css", files.get("index.html")]])), true);
  assert.equal(await edited({}, files => new Map([["moved.html", files.get("index.html")], [...files][1]])), true);
});

test("a file is read again only when its place, time or size changed", async () => {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-site-"));
  try {
    const file = path.join(root, "app.wasm");
    const files = new Map([["app.wasm", file], ["gone.js", path.join(root, "gone.js")]]);
    await writeFile(file, "first");
    await utimes(file, 1, 1);
    const before = await readContents(files);
    assert.equal(before.get("gone.js").digest, null);
    assert.equal((await readContents(files, before)).get("app.wasm"), before.get("app.wasm"));
    await utimes(file, 2, 2);
    const touched = await readContents(files, before);
    assert.notEqual(touched.get("app.wasm"), before.get("app.wasm"));
    assert.equal(touched.get("app.wasm").digest, before.get("app.wasm").digest);
    await writeFile(path.join(root, "other.wasm"), "first");
    await utimes(path.join(root, "other.wasm"), 1, 1);
    assert.notEqual((await readContents(new Map([["app.wasm", path.join(root, "other.wasm")]]), before)).get("app.wasm"), before.get("app.wasm"));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});
