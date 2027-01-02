// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The services of code splitting, in a generated host whose program loads parts of itself when it first needs them: its
// pieces, published as <app>.<piece>.lazy.wasm. A piece imports what it uses from the main module and fills its own slots of
// the main module's table.

import { NetWasmHostError } from "./managed-errors.mjs";

const mainModule = "netwasm.split.main";
const exportPrefix = "netwasm.split.";
const buildSection = "netwasm.build";
const pieceName = /\.([a-z0-9-]+)\.lazy\.wasm$/u;

// The main module and its pieces have the id of their build. A piece imports functions by number, so one of another build
// may link and then call the wrong ones.
const buildOf = module => {
  const [section] = WebAssembly.Module.customSections(module, buildSection);
  return section === undefined ? undefined : new TextDecoder().decode(section);
};

function assertSameBuild(main, piece, name) {
  const build = buildOf(piece);
  if (build !== undefined && build === buildOf(main)) return;
  throw new NetWasmHostError(`${name} and the main module come from different builds. Deploy all the files of one build, and `
    + "check that the server or browser did not keep an old copy.");
}

// `source` has the compiled main module, the published pieces, and `load`, which gives the compiled module of one.
function createPieces(host, { files, load, main }) {
  // The compiler numbers the pieces in the ordinal order of their names.
  const names = files.map(file => pieceName.exec(file.name)[1]).sort();
  const byName = new Map(files.map(file => [pieceName.exec(file.name)[1], file]));
  const loaded = new Set();
  const pending = new Map();

  const link = async name => {
    const file = byName.get(name);
    if (file === undefined) throw new NetWasmHostError(`the app has no lazily loaded piece '${name}'`);
    const piece = await load(file);
    assertSameBuild(main, piece, file.name);
    const imports = WebAssembly.Module.imports(piece).map(({ name: needed }) => [needed, host.exports[exportPrefix + needed]]);
    await WebAssembly.instantiate(piece, { [mainModule]: Object.fromEntries(imports) });
    loaded.add(name);
    return names.indexOf(name);
  };

  return Object.freeze({
    isLoaded: name => loaded.has(name),
    // One load serves all that ask for a piece meanwhile. After one that failed, the next starts again.
    load(name) {
      if (!pending.has(name)) pending.set(name, link(name).finally(() => pending.delete(name)));
      return pending.get(name);
    },
    nameOf: number => names[number],
  });
}

const piecesOf = host => host.pieces ??= createPieces(host, host.pieceSource);

export const isPieceLoaded = host => name => piecesOf(host).isLoaded(name);
export const loadPiece = host => name => piecesOf(host).load(name);

// Code of a piece ran before the piece was loaded. The program traps once this returns.
export const reportPieceNotLoaded = host => number => {
  console.error(`Code from lazily loaded piece '${piecesOf(host).nameOf(number)}' ran before the piece was loaded, so the `
    + "program stops. Call it through NetWasm.Splitting.LazyModule.LoadAsync.");
};
