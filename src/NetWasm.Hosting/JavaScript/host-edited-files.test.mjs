// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import { createTestProgram, moduleBytes } from "./host-app.test-support.mjs";
import { createEditedFileLoader } from "./host-edited-files.mjs";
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
    downloads: [], edits: [], listed: [], takes: true,
    publish(published) {
      site.names = published;
      site.files = [program, ...(published === null ? [] : [{ name: "App.names", kind: "type-names", sha256: hash(published) }])];
    },
    read: async file => { site.downloads.push(file.name + (file.query ?? "")); return file.kind === "program" ? moduleBytes : site.names; },
    listFiles: async url => { site.listed.push(url); return site.files; },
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
    digest: (algorithm, bytes) => crypto.subtle.digest(algorithm, bytes),
    fetch: async url => new Response(url.endsWith("/App.wasm?load-patch") ? moduleBytes : site.names),
    loadFiles: createEditedFileLoader(site),
    quietTimer: null,
    requestIdle() {},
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
});

test("an edit that adds no type downloads no names", async () => {
  const site = createSite(names([5, "App.Broken"]));
  await load(site);
  await site.edits[0]();
  assert.deepEqual(site.listed, [baseUrl]);
  assert.deepEqual(site.downloads, []);
  site.publish(names([6, "App.Added"]));
  await site.edits[0]();
  await site.edits[0]();
  assert.deepEqual(site.downloads, ["App.names"]);
});

test("names that cannot be read again leave the old ones", async () => {
  const site = createSite(names([5, "App.Broken"]));
  const { files } = await load(site);
  site.publish(Uint8Array.of(1));
  await site.edits[0]();
  site.publish(null);
  await site.edits[0]();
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
