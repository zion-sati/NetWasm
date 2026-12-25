// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { mkdir, mkdtemp, rm, utimes, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";

import { findPatchedPrograms, patchFile, readContents } from "./netwasm-site-changes.mjs";

// A site of two programs and a page, and what a build that writes `edits` over it asks of a running page.
async function edited(edits, remap = files => files) {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-site-"));
  try {
    await mkdir(path.join(root, "workers"));
    const names = ["index.html", "app.wasm", "app.wasm.type-symbols", "app.wasm.method-symbols", "deployment.json", "startup.json", "app.mjs",
      "workers/sum.wasm", "workers/deployment.json"];
    const files = new Map(names.map(name => [name, path.join(root, name)]));
    for (const file of files.values()) await writeFile(file, "first");
    const before = await readContents(files);
    for (const [name, text] of Object.entries(edits)) await writeFile(path.join(root, name), text);
    return await findPatchedPrograms(before, await readContents(remap(files), before));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
}

test("a build that writes the same files again changes nothing", async () => {
  assert.deepEqual(await edited({}), []);
  assert.deepEqual(await edited({ "app.wasm": "first", "app.wasm.patch.wasm": "stale" }), []);
});

test("a program with a patch beside it is patched, with the files that describe it", async () => {
  const program = { "app.wasm": "edited", "app.wasm.patch.wasm": "patch", "app.wasm.method-symbols": "edited",
    "app.wasm.type-symbols": "edited", "deployment.json": "edited", "startup.json": "edited" };
  assert.deepEqual(await edited(program), ["app.wasm"]);
  assert.deepEqual(await edited({ ...program, "workers/sum.wasm": "edited", "workers/sum.wasm.patch.wasm": "patch",
    "workers/deployment.json": "edited" }), ["app.wasm", "workers/sum.wasm"]);
});

test("anything else needs a page that loads again", async () => {
  const program = { "app.wasm": "edited", "app.wasm.patch.wasm": "patch" };
  assert.equal(await edited({ "app.wasm": "edited" }), null);
  assert.equal(await edited({ ...program, "index.html": "edited" }), null);
  assert.equal(await edited({ ...program, "app.mjs": "edited" }), null);
  assert.equal(await edited({ ...program, "workers/deployment.json": "edited" }), null);
  assert.equal(await edited({ ...program, "workers/sum.wasm": "edited" }), null);
  assert.equal(await edited(program, files => new Map([...files].filter(([name]) => name !== "index.html"))), null);
  assert.equal(await edited({}, files => new Map([...files].filter(([name]) => name !== "app.wasm"))), null);
  assert.equal(await edited({}, files => new Map([...files, ["new.css", files.get("index.html")]])), null);
});

test("what a build says of null in the exports' types is no change", async () => {
  const describe = (result, nonNullable) => JSON.stringify({ exports: [{ name: "Text", parameters: [result], result,
    nonNullableParameters: [nonNullable], nonNullableResult: nonNullable }] });
  const changed = async (first, second) => {
    const root = await mkdtemp(path.join(tmpdir(), "netwasm-site-"));
    try {
      const files = new Map([["browser/interop.json", path.join(root, "interop.json")]]);
      await writeFile(files.get("browser/interop.json"), first);
      const before = await readContents(files);
      await writeFile(files.get("browser/interop.json"), second);
      return await findPatchedPrograms(before, await readContents(files)) === null;
    } finally {
      await rm(root, { recursive: true, force: true });
    }
  };
  assert.equal(await changed(describe("string", false), describe("string", true)), false);
  assert.equal(await changed(describe("string", true), describe("object", true)), true);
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
    assert.equal(patchFile("a/app.wasm"), "a/app.wasm.patch.wasm");
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});
