// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createTestProgram, moduleBytes, withInterfaceId } from "./host-app.test-support.mjs";
import { createCustomHost } from "./host-custom.mjs";
import { takePieceLoader } from "./host-given-pieces.mjs";
import { pieceFile, pieceModule } from "./host-pieces.test-support.mjs";
import { readOptionalStackTraceSymbols } from "./optional-symbol-sidecars.mjs";
import { symbolSidecar } from "./symbol-sidecar-reader.test.mjs";

const compiled = new WebAssembly.Module(moduleBytes);
const types = { name: "App.wasm.type-symbols", kind: "type-names", size: 1, sha256: "" };

function custom({ files = [], readStackTraceNames, takePieceLoader: take, ...program } = {}) {
  const seen = {};
  const createHost = createCustomHost({
    arguments: [], environment: [], exports: ["call"], files, modules: {}, readStackTraceNames, takePieceLoader: take,
    program: createTestProgram({ ...program, seen }),
  });
  return { seen, createHost };
}

test("createHost() gives what open() gives", async () => {
  const { createHost } = custom({ call: value => value + 1 });
  const app = await createHost(compiled);
  assert.deepEqual(Object.keys(app), ["call", "close", "failure"]);
  assert.equal(app.call(1), 2);
  await app.close();
  assert.equal(await app.failure, null);
});

test("the caller's files and options reach the program", async () => {
  const { seen, createHost } = custom({ files: [types] });
  const names = Uint8Array.of(7);
  const app = await createHost(compiled, { readFile: file => file === types ? names : undefined, environment: { A: "1" } });
  assert.equal(seen.wasi.files.get("App.wasm.type-symbols"), names);
  assert.deepEqual(seen.wasi.environment, [{ name: "A", value: "1" }]);
  await app.close();
});

test("stack traces have the names of the caller's file when the build publishes one", async () => {
  const names = symbolSidecar(2, [{ id: 7, strings: ["App.Work()"] }]);
  const file = { name: "App.wasm.method-symbols", kind: "stack-trace-names", size: names.length, sha256: "" };
  const { seen, createHost } = custom({ files: [file], readStackTraceNames: readOptionalStackTraceSymbols });
  const lines = [];
  const app = await createHost(compiled, { readFile: () => names, stderr: line => lines.push(line) });
  seen.host.reporter.reportTerminalEvent(5, null, "at method#7");
  await app.close();
  assert.ok(lines.includes("at App.Work()"), lines.join("\n"));
});

test("one host opens several independent apps", async () => {
  const { createHost } = custom();
  const [first, second] = await Promise.all([createHost(compiled), createHost(compiled)]);
  await first.close();
  assert.equal(second.call(3), 3);
  await second.close();
});

test("bytes are refused with what to do instead", async () => {
  await assert.rejects(custom().createHost(moduleBytes), { name: "TypeError", message: /WebAssembly\.compile\(\)/ });
});

test("a split app loads its pieces with the caller's function", async () => {
  const piece = pieceFile("reports");
  const { seen, createHost } = custom({ files: [types, piece], takePieceLoader });
  const read = [];
  const answers = [pieceModule("1"), Uint8Array.of(1), Promise.reject(new Error("offline"))];
  answers[2].catch(() => {});
  const asked = [];
  const app = await createHost(compiled, {
    loadPiece: file => {
      asked.push(file);
      return answers.shift();
    },
    readFile: file => { read.push(file); },
  });
  assert.deepEqual(read, [types], "a piece is no file to read at the start");
  const { files, load, main } = seen.host.pieceSource;
  assert.deepEqual(files, [piece]);
  assert.equal(main, compiled);
  assert.deepEqual(asked, []);
  assert.ok(await load(piece) instanceof WebAssembly.Module);
  await assert.rejects(load(piece), { name: "TypeError", message: /compiled WebAssembly\.Module for App\.reports\.lazy\.wasm/ });
  await assert.rejects(load(piece), error => error.name === "NetWasmHostError"
    && error.message === "loadPiece() failed for App.reports.lazy.wasm" && error.cause.message === "offline");
  assert.deepEqual(asked, [piece, piece, piece]);
  await app.close();
});

test("loadPiece is required by a split app and unknown to another", async () => {
  const split = custom({ files: [pieceFile("reports"), pieceFile("editor")], takePieceLoader });
  await assert.rejects(split.createHost(compiled), {
    name: "TypeError", message: "createHost() needs the option 'loadPiece', for App.reports.lazy.wasm, App.editor.lazy.wasm",
  });
  await assert.rejects(custom().createHost(compiled, { loadPiece() {} }), /'loadPiece' is unsupported/);
});

test("wrong options and another build's module are refused", async () => {
  const { createHost } = custom();
  await assert.rejects(createHost(compiled, null), TypeError);
  await assert.rejects(createHost(compiled, { unknown: 1 }), /'unknown' is unsupported/);
  await assert.rejects(createHost(new WebAssembly.Module(withInterfaceId("other"))), /come from different builds/);
});
