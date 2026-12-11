// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { snapshotDeploymentArtifact } from "./deployment-artifact.mjs";

// Code splitting (docs/code-splitting.md): a build can cut a program into a main module and lazily loaded pieces,
// each listed in the deployment manifest as a "lazy-piece" artifact beside the application. The program asks for a
// piece through NetWasm.Splitting.LazyModule, whose host imports (split_is_loaded, split_load, split_not_loaded) this
// loader serves: it reads the piece through the deployment's own artifact reader, checks its SHA-256 against the
// manifest, compiles it and instantiates it against the main module's "netwasm.split." exports, which fills the piece's
// slots of the main module's split table. One read serves concurrent loads of a piece; a failed load leaves the piece
// unloaded, so a later load tries again. Code of a piece that runs before the piece loads stops the program: the
// loader names the piece, and no load settles after that.

export const lazyPieceRole = "lazy-piece";
const pieceMediaType = "application/wasm";
const pieceSuffix = ".lazy.wasm";
const mainImportModule = "netwasm.split.main";
const mainExportPrefix = "netwasm.split.";
const piecePattern = /^[a-z0-9][a-z0-9-]{0,63}$/u;
const digestPattern = /^[0-9a-f]{64}$/u;

// The main module each deployment's pieces belong to, and the loader of each instance of it.
const sources = new WeakMap();
const loaders = new WeakMap();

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
  const names = [...pieces.keys()].sort((left, right) => left < right ? -1 : left > right ? 1 : 0);
  return Object.freeze(names.map((name, number) => Object.freeze({ name, number, artifact: pieces.get(name) })));
}

// Records where the pieces of a compiled main module come from; a module without pieces records nothing.
export function registerLazyPieceSource(module, source) {
  if (source.pieces.length === 0) return;
  if (!(module instanceof WebAssembly.Module)) throw new TypeError("lazily loaded piece module is invalid");
  sources.set(module, source);
}

// Gives an instance of a main module its loader, once the module is instantiated.
export function bindLazyPieceInstance(instance, module) {
  if (!(instance instanceof WebAssembly.Instance)) return;
  const source = sources.get(module);
  if (source === undefined || loaders.has(instance)) return;
  loaders.set(instance, createLazyPieceLoader({ ...source, mainExports: instance.exports }));
}

export function lazyPieceLoaderFor(instance) {
  const loader = instance === null || instance === undefined ? undefined : loaders.get(instance);
  if (loader === undefined) throw new Error("this deployment has no lazily loaded pieces");
  return loader;
}

// The host services LazyModuleHost imports, for the instance the reader gives when they are called.
export function createLazyPieceServices(readInstance, report = message => console.error(message)) {
  return Object.freeze({
    split_is_loaded: piece => lazyPieceLoaderFor(readInstance?.()).isLoaded(piece),
    split_load: piece => lazyPieceLoaderFor(readInstance?.()).load(piece),
    // A piece's stand-in ran before the piece loaded. This reports it and returns, and the stand-in's trap stops the
    // program. Nothing here may throw: a thrown error would reach the program's exception handling instead.
    split_not_loaded: number => reportNotLoaded(readInstance, number, report),
  });
}

function reportNotLoaded(readInstance, number, report) {
  let name = `#${String(number)}`;
  try {
    name = lazyPieceLoaderFor(readInstance?.()).stop(number);
  } catch {
    // Without a loader the piece is named by its number.
  }
  try {
    report(`Code from lazily loaded piece '${name}' ran before the piece was loaded, so the program stops. ` +
      "Call it through NetWasm.Splitting.LazyModule.LoadAsync.");
  } catch {
    // The trap that follows still stops the program.
  }
}

export function createLazyPieceLoader({
  pieces,
  readArtifact,
  hashBytes,
  compileModule = bytes => WebAssembly.compile(bytes),
  instantiate = (module, imports) => WebAssembly.instantiate(module, imports),
  mainExports,
}) {
  if (typeof readArtifact !== "function" || typeof hashBytes !== "function"
      || typeof compileModule !== "function" || typeof instantiate !== "function") {
    throw new TypeError("lazily loaded piece actions are invalid");
  }
  if (mainExports === null || typeof mainExports !== "object") {
    throw new TypeError("lazily loaded piece main exports are invalid");
  }
  const byName = new Map(pieces.map(piece => [piece.name, piece]));
  const byNumber = new Map(pieces.map(piece => [piece.number, piece.name]));
  const loaded = new Set();
  const pending = new Map();
  // Set when the program stops (a piece's code ran before the piece loaded). A load asked for after that, or one that
  // completes after it, never settles, so nothing of the program resumes on its unwound stacks.
  let stopped = false;
  const never = new Promise(() => {});
  const nameOf = number => byNumber.get(number) ?? `#${String(number)}`;

  const loadPiece = async piece => {
    const transportBytes = await readArtifact(piece.artifact, null);
    if (!(transportBytes instanceof Uint8Array)) {
      throw new TypeError("lazily loaded piece reader returned invalid bytes");
    }
    // One copy the transport cannot change: the bytes hashed are the bytes compiled.
    const bytes = new Uint8Array(transportBytes);
    const digest = await hashBytes(bytes);
    if (typeof digest !== "string" || !digestPattern.test(digest)) {
      throw new TypeError("lazily loaded piece hasher returned an invalid digest");
    }
    if (digest !== piece.artifact.sha256) {
      throw new Error(`lazily loaded piece '${piece.name}' failed its integrity check`);
    }
    const module = await compileModule(bytes, piece.artifact);
    const linked = {};
    for (const required of WebAssembly.Module.imports(module)) {
      const value = mainExports[mainExportPrefix + required.name];
      if (required.module !== mainImportModule || value === undefined) {
        throw new Error(
          `lazily loaded piece '${piece.name}' imports ${required.module}.${required.name}, which the main module lacks`);
      }
      linked[required.name] = value;
    }
    await instantiate(module, { [mainImportModule]: linked });
    loaded.add(piece.name);
    return piece.number;
  };

  return Object.freeze({
    isLoaded(name) {
      return loaded.has(name);
    },
    // The name of the piece the build numbered `number`, for the message of a call that ran before its piece loaded.
    nameOf,
    // The program stopped because the piece numbered `number` ran before it loaded; gives that piece's name.
    stop(number) {
      stopped = true;
      return nameOf(number);
    },
    load(name) {
      if (stopped) return never;
      const piece = typeof name === "string" ? byName.get(name) : undefined;
      if (piece === undefined) {
        return Promise.reject(new Error(`the deployment has no lazily loaded piece '${String(name)}'`));
      }
      if (loaded.has(name)) return Promise.resolve(piece.number);
      let promise = pending.get(name);
      if (promise === undefined) {
        promise = loadPiece(piece).finally(() => pending.delete(name)).then(
          number => (stopped ? never : number),
          error => (stopped ? never : Promise.reject(error)));
        pending.set(name, promise);
      }
      return promise;
    },
  });
}
