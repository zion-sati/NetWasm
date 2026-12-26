// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { snapshotDeploymentArtifact } from "./deployment-artifact.mjs";

// Code splitting (docs/code-splitting.md): a build can cut a program into a main module and lazily loaded pieces,
// each listed in the deployment manifest as a "lazy-piece" artifact beside the application.

const lazyPieceRole = "lazy-piece";
const pieceMediaType = "application/wasm";
const pieceSuffix = ".lazy.wasm";
const piecePattern = /^[a-z0-9][a-z0-9-]{0,63}$/u;

// The deployment's pieces, by name: each is "<application path without .wasm>.<name>.lazy.wasm", numbered by its
// name's place in the ordinal order of all names, as the compiler numbers them.
export function selectLazyPieceArtifacts(artifacts, application) {
  if (!Array.isArray(artifacts)) throw new TypeError("deployment artifacts are invalid");
  const stem = application.relativePath.endsWith(".wasm")
    ? application.relativePath.slice(0, -".wasm".length)
    : application.relativePath;
  const pieces = new Map();
  for (const value of artifacts) {
    if (value?.role !== lazyPieceRole) continue;
    const artifact = snapshotDeploymentArtifact(value);
    if (artifact.mediaType !== pieceMediaType) {
      throw new TypeError("lazily loaded piece artifact has an invalid media type");
    }
    const path = artifact.relativePath;
    const name = path.startsWith(`${stem}.`) && path.endsWith(pieceSuffix)
      ? path.slice(stem.length + 1, -pieceSuffix.length)
      : null;
    if (name === null || !piecePattern.test(name)) {
      throw new TypeError(`lazily loaded piece artifact '${path}' is not named beside the application`);
    }
    if (pieces.has(name)) throw new TypeError(`lazily loaded piece '${name}' is duplicated`);
    pieces.set(name, artifact);
  }
  const names = [...pieces.keys()].sort();
  return Object.freeze(names.map((name, number) => Object.freeze({ name, number, artifact: pieces.get(name) })));
}
