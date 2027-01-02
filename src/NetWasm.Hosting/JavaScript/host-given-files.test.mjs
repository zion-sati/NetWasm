// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { runInNewContext } from "node:vm";
import { readGivenFiles } from "./host-given-files.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const types = { name: "App.wasm.type-symbols", kind: "type-names" };
const zones = { name: "App.wasm.tz-info", kind: "time-zones" };

test("each file is asked for once, all at once", async () => {
  const asked = [];
  const release = Promise.withResolvers();
  const reading = readGivenFiles([types, zones], file => {
    asked.push(file);
    return file === types ? release.promise : new Uint8Array([2]).buffer;
  });
  assert.deepEqual(asked, [types, zones]);
  release.resolve(Uint8Array.of(1));
  const { byKind, byName } = await reading;
  assert.deepEqual(byKind.get("type-names"), Uint8Array.of(1));
  assert.deepEqual(byName.get("App.wasm.tz-info"), Uint8Array.of(2));
});

test("bytes of another realm are bytes", async () => {
  const foreign = runInNewContext("new Uint8Array([3])");
  assert.equal((await readGivenFiles([types], () => foreign)).byKind.get("type-names"), foreign);
});

test("name files that are not given are left out", async () => {
  for (const readFile of [undefined, () => undefined, () => { throw new Error("no"); }]) {
    assert.equal((await readGivenFiles([types], readFile)).byKind.size, 0);
  }
});

test("time zone data that is not given is named", async () => {
  const cause = new Error("no");
  await assert.rejects(readGivenFiles([types, zones]),
    { name: "TypeError", message: "createHost() needs the option 'readFile', for App.wasm.tz-info" });
  await assert.rejects(readGivenFiles([zones], () => undefined), error =>
    error instanceof NetWasmHostError && error.message === "readFile() returned nothing for App.wasm.tz-info, which the app needs");
  await assert.rejects(readGivenFiles([zones], () => Promise.reject(cause)), error =>
    error instanceof NetWasmHostError && error.message === "readFile() failed for App.wasm.tz-info" && error.cause === cause);
});

test("anything but bytes is refused, for a name file too", async () => {
  await assert.rejects(readGivenFiles([types], () => "text"),
    { name: "TypeError", message: "readFile() must return a Uint8Array or an ArrayBuffer for App.wasm.type-symbols" });
  await assert.rejects(readGivenFiles([types], "text"), { name: "TypeError", message: /must be a function/ });
});
