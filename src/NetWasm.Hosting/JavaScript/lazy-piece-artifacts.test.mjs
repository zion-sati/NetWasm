// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { selectLazyPieceArtifacts } from "./lazy-piece-artifacts.mjs";

const artifact = (role, relativePath) => Object.freeze({
  mediaType: "application/wasm", relativePath, role, schemaVersion: 1, sha256: "0".repeat(64),
});
const pieceArtifact = piece => artifact("lazy-piece", `app.${piece}.lazy.wasm`);
const application = artifact("application", "app.wasm");

test("pieces are numbered by the ordinal order of their names", () => {
  const pieces = selectLazyPieceArtifacts(
    [pieceArtifact("zeta"), application, pieceArtifact("alpha"), pieceArtifact("b-2")], application);
  assert.deepEqual(pieces.map(piece => [piece.name, piece.number]), [["alpha", 0], ["b-2", 1], ["zeta", 2]]);
  assert.deepEqual(selectLazyPieceArtifacts([application], application), []);
  assert.throws(() => selectLazyPieceArtifacts(null, application), /are invalid/u);
  assert.throws(() => selectLazyPieceArtifacts([pieceArtifact("a"), pieceArtifact("a")], application), /duplicated/u);
  assert.throws(() => selectLazyPieceArtifacts([application, pieceArtifact("Bad")], application), /not named/u);
  assert.throws(() => selectLazyPieceArtifacts(
    [application, { ...pieceArtifact("charts"), mediaType: "text/plain" }], application), /media type/u);
});

test("a piece is named after its application's file", () => {
  const plain = artifact("application", "app");
  assert.deepEqual(selectLazyPieceArtifacts([plain, pieceArtifact("charts")], plain).map(piece => piece.name), ["charts"]);
  for (const path of ["other.charts.lazy.wasm", "app.charts.wasm"]) {
    assert.throws(() => selectLazyPieceArtifacts([artifact("lazy-piece", path)], application), /not named/u);
  }
});
