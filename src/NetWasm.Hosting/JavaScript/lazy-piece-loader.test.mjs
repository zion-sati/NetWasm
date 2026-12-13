// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import {
  bindLazyPieceInstance,
  createLazyPieceLoader,
  createLazyPieceServices,
  lazyPieceLoaderFor,
  registerLazyPieceSource,
  selectLazyPieceArtifacts,
} from "./lazy-piece-loader.mjs";

const encoder = new TextEncoder();
const name = text => [encoder.encode(text).length, ...encoder.encode(text)];
const section = (id, contents) => [id, contents.length, ...contents];
const header = [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00];
const typeSection = section(1, [1, 0x60, 0, 1, 0x7f]); // () -> i32
const body = value => [4, 0, 0x41, value, 0x0b]; // i32.const value

// The main module: a split table of two slots, a memory and a function, exported as the split contract names them.
const mainBytes = new Uint8Array([
  ...header,
  ...typeSection,
  ...section(3, [1, 0]),
  ...section(4, [1, 0x70, 0x00, 2]),
  ...section(5, [1, 0x00, 1]),
  ...section(7, [3,
    ...name("netwasm.split.table"), 1, 0,
    ...name("netwasm.split.memory"), 2, 0,
    ...name("netwasm.split.f0"), 0, 0]),
  ...section(10, [1, ...body(7)]),
]);

// A piece: imports the main module's table and function, and fills table slot 1 with its own function (42).
const pieceBytes = new Uint8Array([
  ...header,
  ...typeSection,
  ...section(2, [2,
    ...name("netwasm.split.main"), ...name("table"), 1, 0x70, 0x00, 2,
    ...name("netwasm.split.main"), ...name("f0"), 0, 0]),
  ...section(3, [1, 0]),
  ...section(9, [1, 0x00, 0x41, 1, 0x0b, 1, 1]),
  ...section(10, [1, ...body(42)]),
]);

const sha256 = bytes => createHash("sha256").update(bytes).digest("hex");
const hashBytes = async bytes => sha256(bytes);
const pieceArtifact = (piece, digest = sha256(pieceBytes)) => Object.freeze({
  mediaType: "application/wasm",
  relativePath: `app.${piece}.lazy.wasm`,
  role: "lazy-piece",
  schemaVersion: 1,
  sha256: digest,
});
const application = Object.freeze({
  mediaType: "application/wasm", relativePath: "app.wasm", role: "application", schemaVersion: 1, sha256: "0".repeat(64),
});

async function mainInstance() {
  return (await WebAssembly.instantiate(mainBytes)).instance;
}

async function loaderFor(artifacts, readArtifact) {
  const instance = await mainInstance();
  const loader = createLazyPieceLoader({
    pieces: selectLazyPieceArtifacts([application, ...artifacts], application),
    readArtifact,
    hashBytes,
    mainExports: instance.exports,
  });
  return { instance, loader, table: instance.exports["netwasm.split.table"] };
}

test("loading a piece fills its table slots and marks it loaded", async () => {
  const reads = [];
  const { loader, table } = await loaderFor([pieceArtifact("charts")], async artifact => {
    reads.push(artifact.relativePath);
    return pieceBytes;
  });
  assert.equal(loader.isLoaded("charts"), false);
  assert.equal(table.get(1), null);
  assert.equal(await loader.load("charts"), 0);
  assert.equal(loader.isLoaded("charts"), true);
  assert.equal(table.get(1)(), 42);
  assert.equal(await loader.load("charts"), 0);
  assert.deepEqual(reads, ["app.charts.lazy.wasm"]);
});

test("a piece whose digest differs from the manifest is rejected and stays unloaded", async () => {
  const { loader, table } = await loaderFor([pieceArtifact("charts", "f".repeat(64))], async () => pieceBytes);
  await assert.rejects(loader.load("charts"), error => error instanceof Error && /integrity/u.test(error.message));
  assert.equal(loader.isLoaded("charts"), false);
  assert.equal(table.get(1), null);
});

test("concurrent loads of a piece share one read", async () => {
  let reads = 0;
  let release;
  const gate = new Promise(resolve => { release = resolve; });
  const { loader } = await loaderFor([pieceArtifact("charts")], async () => {
    reads++;
    await gate;
    return pieceBytes;
  });
  const first = loader.load("charts");
  const second = loader.load("charts");
  assert.equal(first, second);
  assert.equal(loader.isLoaded("charts"), false);
  release();
  assert.deepEqual(await Promise.all([first, second]), [0, 0]);
  assert.equal(reads, 1);
  assert.equal(loader.isLoaded("charts"), true);
});

test("a failed load leaves the piece unloaded and a later load tries again", async () => {
  let reads = 0;
  const { loader, table } = await loaderFor([pieceArtifact("charts")], async () => {
    reads++;
    if (reads === 1) throw new Error("network down");
    return pieceBytes;
  });
  await assert.rejects(loader.load("charts"), /network down/u);
  assert.equal(loader.isLoaded("charts"), false);
  assert.equal(await loader.load("charts"), 0);
  assert.equal(reads, 2);
  assert.equal(loader.isLoaded("charts"), true);
  assert.equal(table.get(1)(), 42);
});

test("an unknown piece is rejected", async () => {
  let reads = 0;
  const { loader } = await loaderFor([pieceArtifact("charts")], async () => { reads++; return pieceBytes; });
  await assert.rejects(loader.load("tables"), /no lazily loaded piece 'tables'/u);
  assert.equal(loader.isLoaded("tables"), false);
  assert.equal(reads, 0);
});

test("pieces are numbered by the ordinal order of their names", () => {
  const pieces = selectLazyPieceArtifacts(
    [pieceArtifact("zeta"), application, pieceArtifact("alpha"), pieceArtifact("b-2")], application);
  assert.deepEqual(pieces.map(piece => [piece.name, piece.number]), [["alpha", 0], ["b-2", 1], ["zeta", 2]]);
  assert.deepEqual(selectLazyPieceArtifacts([application], application), []);
  assert.throws(() => selectLazyPieceArtifacts([application, pieceArtifact("Bad")], application), /not named/u);
  assert.throws(() => selectLazyPieceArtifacts(
    [application, { ...pieceArtifact("charts"), mediaType: "text/plain" }], application), /media type/u);
});

test("a registered module's instances serve split_is_loaded and split_load", async () => {
  const module = new WebAssembly.Module(mainBytes);
  registerLazyPieceSource(module, {
    pieces: selectLazyPieceArtifacts([application, pieceArtifact("charts")], application),
    readArtifact: async () => pieceBytes,
    hashBytes,
    compileModule: bytes => WebAssembly.compile(bytes),
  });
  const instance = await WebAssembly.instantiate(module);
  bindLazyPieceInstance(instance, module);
  const services = createLazyPieceServices(() => instance);
  assert.equal(services.split_is_loaded("charts"), false);
  assert.equal(await services.split_load("charts"), 0);
  assert.equal(services.split_is_loaded("charts"), true);
  assert.equal(lazyPieceLoaderFor(instance).isLoaded("charts"), true);
});

// Settles to "pending" when the promise has not settled after the queued work of the current turn has run.
const settled = promise => Promise.race([
  promise.then(() => "fulfilled", () => "rejected"),
  new Promise(resolve => setTimeout(() => resolve("pending"), 20)),
]);

test("a piece's code that runs before the piece loads stops the program: it is named, and no load settles after",
  async () => {
    let release;
    const gate = new Promise(resolve => { release = resolve; });
    const module = new WebAssembly.Module(mainBytes);
    registerLazyPieceSource(module, {
      pieces: selectLazyPieceArtifacts([application, pieceArtifact("charts"), pieceArtifact("maps")], application),
      readArtifact: async () => { await gate; return pieceBytes; },
      hashBytes,
      compileModule: bytes => WebAssembly.compile(bytes),
    });
    const instance = await WebAssembly.instantiate(module);
    bindLazyPieceInstance(instance, module);
    const reports = [];
    const services = createLazyPieceServices(() => instance, message => reports.push(message));
    const inFlight = services.split_load("charts");

    assert.equal(services.split_not_loaded(1), undefined);
    assert.deepEqual(reports, [
      "Code from lazily loaded piece 'maps' ran before the piece was loaded, so the program stops. " +
      "Call it through NetWasm.Splitting.LazyModule.LoadAsync.",
    ]);
    release();
    assert.equal(await settled(inFlight), "pending");
    assert.equal(await settled(services.split_load("maps")), "pending");
  });

test("the not-loaded report never throws: without a loader it names the piece by number, and a failing report is "
  + "dropped", () => {
  const reports = [];
  assert.equal(createLazyPieceServices(undefined, message => reports.push(message)).split_not_loaded(3), undefined);
  assert.match(reports[0], /piece '#3' ran before/u);
  assert.equal(createLazyPieceServices(undefined, () => { throw new Error("no console"); }).split_not_loaded(3),
    undefined);
});

test("a piece's number gives its name, and a number the deployment lacks gives the number", () => {
  const loader = createLazyPieceLoader({
    pieces: selectLazyPieceArtifacts([application, pieceArtifact("maps"), pieceArtifact("charts")], application),
    readArtifact: async () => pieceBytes,
    hashBytes,
    mainExports: {},
  });
  assert.equal(loader.nameOf(0), "charts");
  assert.equal(loader.nameOf(1), "maps");
  assert.equal(loader.nameOf(2), "#2");
});

test("a program without pieces has no loader", async () => {
  const module = new WebAssembly.Module(mainBytes);
  registerLazyPieceSource(module, { pieces: [], readArtifact: async () => pieceBytes, hashBytes });
  const instance = await WebAssembly.instantiate(module);
  bindLazyPieceInstance(instance, module);
  assert.throws(() => lazyPieceLoaderFor(instance), /no lazily loaded pieces/u);
  assert.throws(() => createLazyPieceServices(undefined).split_is_loaded("charts"), /no lazily loaded pieces/u);
});
