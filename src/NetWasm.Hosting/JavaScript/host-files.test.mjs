// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import { createHostFileReader, loadHostFiles } from "./host-files.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const sha256 = bytes => createHash("sha256").update(bytes).digest("hex");
const content = Uint8Array.of(1, 2, 3);
const digest = (algorithm, bytes) => crypto.subtle.digest(algorithm, bytes);

test("a file is read beside the host and must be the build's", async () => {
  const asked = [];
  const read = createHostFileReader({
    baseUrl: "https://example.test/app/netwasm.page.mjs", digest,
    fetch: async url => { asked.push(url); return new Response(content); },
  });
  assert.deepEqual(await read({ name: "My App.wasm", sha256: sha256(content) }), content);
  await read({ name: "My App.wasm", sha256: sha256(content), query: "?load-patch" });
  assert.deepEqual(asked, ["https://example.test/app/My%20App.wasm", "https://example.test/app/My%20App.wasm?load-patch"]);
  await assert.rejects(read({ name: "App.wasm", sha256: sha256(Uint8Array.of(9)) }), error =>
    error instanceof NetWasmHostError && /^App\.wasm is not the file this build published/.test(error.message));
});

test("a file the server does not have is named", async () => {
  const read = createHostFileReader({
    baseUrl: "https://example.test/", digest, fetch: async () => new Response(null, { status: 404 }),
  });
  await assert.rejects(read({ name: "App.wasm", sha256: "" }), { message: "App.wasm could not be downloaded (HTTP status 404)" });
});

const program = { name: "App.wasm", kind: "program" };
const load = (files, failing = []) => loadHostFiles(files, {
  compile: async bytes => ({ compiled: bytes }),
  read: async file => {
    if (failing.includes(file.kind)) throw new Error(`no ${file.name}`);
    return `bytes of ${file.name}`;
  },
});

test("the program is compiled, and the other files are kept by kind and name", async () => {
  const loaded = await load([{ name: "App.wasm.tz-info", kind: "time-zones" }, program, { name: "App.wasm.type-symbols", kind: "type-names" }]);
  assert.deepEqual(loaded.module, { compiled: "bytes of App.wasm" });
  assert.deepEqual([...loaded.files.byKind], [["time-zones", "bytes of App.wasm.tz-info"], ["type-names", "bytes of App.wasm.type-symbols"]]);
  assert.equal(loaded.files.byName.get("App.wasm.tz-info"), "bytes of App.wasm.tz-info");
});

test("a name file that cannot be read is left out", async () => {
  const loaded = await load([program, { name: "t", kind: "type-names" }, { name: "m", kind: "stack-trace-names" }],
    ["type-names", "stack-trace-names"]);
  assert.equal(loaded.files.byKind.size, 0);
  assert.equal(loaded.files.byName.size, 0);
});

test("a program or time zone data that cannot be read fails the load", async () => {
  await assert.rejects(load([program], ["program"]), { message: "no App.wasm" });
  await assert.rejects(load([program, { name: "tz", kind: "time-zones" }], ["time-zones"]), { message: "no tz" });
});
