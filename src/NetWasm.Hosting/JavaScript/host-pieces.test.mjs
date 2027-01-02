// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { isPieceLoaded, loadPiece, reportPieceNotLoaded } from "./host-pieces.mjs";
import { mainModule, pieceFile, pieceModule } from "./host-pieces.test-support.mjs";

// A running split program, as its C# calls the host.
async function program(load, { files = [pieceFile("reports"), pieceFile("editor")], main = mainModule("build-1") } = {}) {
  const { exports } = await WebAssembly.instantiate(main);
  const host = { exports, pieces: undefined, pieceSource: { files, load, main } };
  return {
    isLoaded: isPieceLoaded(host),
    load: loadPiece(host),
    notLoaded: reportPieceNotLoaded(host),
    table: exports["netwasm.split.table"],
  };
}

test("a loaded piece fills its slots and says its number", async () => {
  const asked = [];
  const app = await program(async file => {
    asked.push(file.name);
    return pieceModule("build-1");
  });
  assert.equal(app.isLoaded("reports"), false);
  assert.equal(app.table.get(1), null);
  // The pieces are numbered by name: editor, reports.
  assert.equal(await app.load("reports"), 1);
  assert.equal(app.isLoaded("reports"), true);
  assert.equal(app.isLoaded("editor"), false);
  assert.equal(app.table.get(1)(), 42);
  assert.deepEqual(asked, ["App.reports.lazy.wasm"]);
});

test("one load serves all that ask, and a failed one is tried again", async () => {
  let loads = 0;
  const app = await program(async () => {
    if (loads++ === 0) throw new Error("offline");
    return pieceModule("build-1");
  });
  const failed = [app.load("editor"), app.load("editor")];
  for (const load of failed) await assert.rejects(load, /offline/);
  assert.equal(loads, 1);
  assert.equal(app.isLoaded("editor"), false);
  assert.deepEqual(await Promise.all([app.load("editor"), app.load("editor")]), [0, 0]);
  assert.equal(loads, 2);
});

test("a piece of another build is refused by name", async () => {
  for (const [main, piece] of [["build-1", "build-2"], ["build-1", undefined], [undefined, undefined]]) {
    const app = await program(async () => pieceModule(piece), { main: mainModule(main) });
    await assert.rejects(app.load("editor"), { name: "NetWasmHostError", message: /App\.editor\.lazy\.wasm.*different builds/ });
    assert.equal(app.isLoaded("editor"), false);
    assert.equal(app.table.get(1), null);
  }
});

test("a piece the app does not have is refused", async () => {
  const app = await program(() => { throw new Error("asked"); });
  await assert.rejects(app.load("charts"), { name: "NetWasmHostError", message: /no lazily loaded piece 'charts'/ });
});

test("code that runs before its piece is reported by the piece's name", async context => {
  const lines = [];
  context.mock.method(console, "error", line => lines.push(line));
  const app = await program();
  assert.equal(app.notLoaded(1), undefined);
  assert.equal(lines.length, 1);
  assert.match(lines[0], /piece 'reports' ran before the piece was loaded.*LoadAsync/);
});
