// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import { createTestProgram, moduleBytes } from "./host-app.test-support.mjs";
import { createEditedFileLoader } from "./host-edited-files.mjs";
import { createDigestDownload } from "./host-file-digest.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { createManagedExceptionTypeResolver } from "./managed-exception-type-resolver.mjs";
import { symbolSidecar, typeSymbol } from "./symbol-sidecar-reader.test.mjs";

const baseUrl = "https://example.test/netwasm.page.mjs";
const hash = bytes => createHash("sha256").update(bytes).digest("hex");
const program = { name: "App.wasm", kind: "program", sha256: hash(moduleBytes) };
const names = (...types) => symbolSidecar(1, types.map(([id, name]) => typeSymbol(id, name)));

// A site whose files an edit replaces, and what was downloaded from it.
function createSite(bytes) {
  const site = {
    downloads: [], edits: [], listed: [], published: new Map(), takes: true,
    publish(published) {
      site.names = published;
      if (published !== null) site.published.set(hash(published), published);
      site.files = [program, ...(published === null ? [] : [{ name: "App.names", kind: "type-names", sha256: hash(published) }])];
    },
    read: async file => { site.downloads.push(file.name + (file.query ?? "")); return file.kind === "program" ? moduleBytes : site.published.get(file.sha256); },
    listFiles: async url => { site.listed.push(url); const { files } = site; await site.arrives; return files; },
    onEdit: prepare => { site.edits.push(prepare); },
    takesLoadPatch: async name => name === program.name && site.takes,
  };
  site.publish(bytes);
  return site;
}

async function load(site) {
  const loaded = await createEditedFileLoader(site)(site.files, { baseUrl, compile: async () => "module", read: site.read });
  site.downloads.length = 0;
  return loaded;
}

test("a patched page names a type added after the first unhandled exception", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const seen = {};
  const createHostPage = createHostPageFactory({
    compile: bytes => WebAssembly.compile(bytes),
    createDownload: createDigestDownload((algorithm, bytes) => crypto.subtle.digest(algorithm, bytes)),
    fetch: async url => new Response(url.endsWith("/App.wasm?load-patch") ? moduleBytes : site.names),
    loadFiles: createEditedFileLoader(site),
  });
  const openPage = createHostPage({ arguments: [], baseUrl, environment: [], modules: {}, program: createTestProgram({ seen }) });
  const lines = [];
  const app = await openPage({ exports: ["call"], files: site.files, options: { stderr: line => lines.push(line) } });
  // The program itself still reads the file it started with.
  assert.deepEqual(seen.wasi.files.get("App.names"), site.names);
  const fail = async type => {
    seen.context.services.report_terminal_exception_v2(type, 0, 0, 0, 0);
    await seen.host.reporter.drain();
  };
  await fail(5);
  site.publish(names([5, "App.Broken"], [6, "App.Added"]));
  await site.edits[0]();
  await fail(6);
  await app.close();
  assert.deepEqual(lines, ["Managed exception #5: <no stored message>", "Managed exception #5 type: App.Broken",
    "Managed exception #6: <no stored message>", "Managed exception #6 type: App.Added"]);
});

test("an exception JavaScript catches has the name of an added type too", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const { files } = await load(site);
  const resolve = createManagedExceptionTypeResolver({ loadArtifacts: async () => ({ typeSymbols: files.byKind.get("type-names") }) });
  assert.deepEqual([await resolve(5), await resolve(6)], ["App.Broken", null]);
  site.publish(names([5, "App.Broken"], [6, "App.Added"]));
  await site.edits[0]();
  assert.deepEqual([await resolve(5), await resolve(6)], ["App.Broken", "App.Added"]);
  assert.equal(files.byKind.get("type-names").buildId, "b".repeat(32));
  // The program itself asks for the file, which the host has read.
  assert.deepEqual(files.byKind.get("type-names").bytes, new Uint8Array(names([5, "App.Broken"])));
});

test("only an exception of a type without a name downloads the names again, once for each edit", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const { files } = await load(site);
  const resolve = createManagedExceptionTypeResolver({ loadArtifacts: async () => ({ typeSymbols: files.byKind.get("type-names") }) });
  // Before an edit there is nothing to read.
  assert.equal(await resolve(6), null);
  assert.deepEqual(site.listed, []);

  site.publish(names([5, "App.Broken"], [6, "App.Added"]));
  site.edits[0]();
  assert.equal(await resolve(5), "App.Broken");
  assert.deepEqual([site.listed, site.downloads], [[], []]);
  assert.deepEqual(await Promise.all([resolve(6), resolve(6), resolve(7)]), ["App.Added", "App.Added", null]);
  assert.deepEqual([site.listed, site.downloads], [[baseUrl], ["App.names"]]);

  site.publish(names([5, "App.Broken"], [6, "App.Added"], [7, "App.Later"]));
  site.edits[0]();
  assert.equal(await resolve(7), "App.Later");
  assert.deepEqual(site.downloads, ["App.names", "App.names"]);
});

test("an exception that is thrown while the names load has its name once they are there", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const { files } = await load(site);
  const resolve = createManagedExceptionTypeResolver({ loadArtifacts: async () => ({ typeSymbols: files.byKind.get("type-names") }) });
  const { promise, resolve: arrive } = Promise.withResolvers();
  site.arrives = promise;
  site.publish(names([5, "App.Broken"], [6, "App.Added"]));
  site.edits[0]();
  const first = resolve(6);
  // The next edit comes before the names of the one before it.
  site.publish(names([5, "App.Broken"], [6, "App.Added"], [7, "App.Later"]));
  site.edits[0]();
  const second = resolve(7);
  arrive();
  assert.deepEqual(await Promise.all([first, second]), ["App.Added", "App.Later"]);
});

test("a program that starts after an edit has the names of the site and not those its page listed", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const listed = site.files;
  site.publish(names([5, "App.Broken"], [6, "App.Added"]));
  const read = async file => {
    if (!site.files.some(({ sha256 }) => sha256 === file.sha256)) throw new Error("another build's");
    return site.read(file);
  };
  const { files } = await createEditedFileLoader(site)(listed, { baseUrl, compile: async () => "module", read });
  assert.equal(files.byKind.get("type-names").types.get(6).displayName, "App.Added");
  // The program reads the file itself too.
  assert.deepEqual(files.byName.get("App.names"), site.names);

  // The names are optional, and another module has others.
  for (const change of [
    () => { site.listFiles = async () => { throw new Error("offline"); }; },
    () => { site.files = site.files.map(file => file.kind === "program" ? { ...file, sha256: "another" } : file); },
  ]) {
    change();
    const without = await createEditedFileLoader(site)(listed, { baseUrl, compile: async () => "module", read: async file => file.kind === "program" ? moduleBytes : read(file) });
    assert.deepEqual([without.module, without.files.byKind.has("type-names")], ["module", false]);
  }
});

// The page is about to load again, and its own program still runs.
test("the names of another module name no type of this one", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const { files } = await load(site);
  site.publish(names([5, "App.Other"], [6, "App.Different"]));
  site.files = site.files.map(file => file.kind === "program" ? { ...file, sha256: "another" } : file);
  site.edits[0]();
  assert.equal(await files.byKind.get("type-names").findAddedType(6), undefined);
  assert.equal(files.byKind.get("type-names").types.get(5).displayName, "App.Broken");
  assert.deepEqual(site.downloads, []);
});

test("names that cannot be read again leave the type without one", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const { files } = await load(site);
  for (const published of [Uint8Array.of(1), null]) {
    site.publish(published);
    site.edits[0]();
    assert.equal(await files.byKind.get("type-names").findAddedType(6), undefined);
  }
  assert.equal(files.byKind.get("type-names").types.get(5).displayName, "App.Broken");
});

test("a build without type names has none after an edit", async () => {
  const site = createSite(null);
  // An edit before the program has loaded has nothing to read.
  const loader = createEditedFileLoader(site);
  await site.edits[0]();
  const { files } = await loader(site.files, { baseUrl, compile: async () => "module", read: site.read });
  site.publish(names([5, "App.Added"]));
  await site.edits[0]();
  assert.equal(files.byKind.get("type-names"), undefined);
  assert.deepEqual(site.listed, []);
});

test("only the program is asked for as one that may be of an earlier build", async () => {
  const site = createSite(names([5, "App.Broken"]));
  await createEditedFileLoader(site)(site.files, { baseUrl, compile: async () => "module", read: site.read });
  assert.deepEqual(site.downloads.sort(), ["App.names", "App.wasm?load-patch"]);
});

test("a program that nothing brings to the newest build starts from the whole module", async () => {
  const site = createSite(names([5, "App.Broken"]));
  site.takes = false;
  const load = files => createEditedFileLoader(site)(files, { baseUrl, compile: async bytes => bytes, read: site.read });
  await load(site.files);
  assert.deepEqual(site.downloads.sort(), ["App.names", "App.wasm"]);

  // The request itself has the server build the module, and the site's list then names the new one.
  const old = site.files;
  const whole = { ...program, sha256: "whole" };
  site.read = async file => {
    if (file.kind === "program" && file !== whole) throw new Error("another build's");
    return file.kind === "program" ? "the whole module" : site.names;
  };
  site.files = [whole];
  assert.equal((await load(old)).module, "the whole module");
  // Without a newer list, the page says what was wrong with its own.
  site.listFiles = async () => { throw new Error("offline"); };
  await assert.rejects(load(old), /another build's/u);
});
