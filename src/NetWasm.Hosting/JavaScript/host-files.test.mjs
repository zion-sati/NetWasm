// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createHostFileReader, loadHostFiles } from "./host-files.mjs";

test("a file is read beside the host, with its reader's query", async () => {
  const asked = [];
  const read = createHostFileReader({
    baseUrl: "https://example.test/app/netwasm.page.mjs", download: async file => { asked.push(file); return "bytes"; },
  });
  assert.equal(await read({ name: "My App.wasm", kind: "program", sha256: "aa" }), "bytes");
  await read({ name: "My App.wasm", sha256: "aa", query: "?load-patch" });
  assert.deepEqual(asked, [
    { name: "My App.wasm", sha256: "aa", url: "https://example.test/app/My%20App.wasm" },
    { name: "My App.wasm", sha256: "aa", url: "https://example.test/app/My%20App.wasm?load-patch" },
  ]);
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
