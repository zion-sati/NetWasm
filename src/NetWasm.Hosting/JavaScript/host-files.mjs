// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The published files of a generated host. The generated open() module lists them, with the digests of its build:
// { name, kind, sha256 }, where a kind is "program", "type-names", "stack-trace-names", "time-zones" or "lazy-piece". A
// program starts from all but its pieces, which it asks for later.

import { NetWasmHostError } from "./managed-errors.mjs";

// A program without them runs on: names read as type#<id>, and frames as method#<id>.
const optionalKinds = new Set(["type-names", "stack-trace-names"]);

// Downloads a file beside `baseUrl`, with the query its reader gave it, and checks that it is the one the build published.
export function createHostFileReader({ baseUrl, digest, fetch }) {
  return async function readHostFile({ name, sha256, query = "" }) {
    const response = await fetch(new URL(encodeURIComponent(name) + query, baseUrl).href);
    if (!response.ok) throw new NetWasmHostError(`${name} could not be downloaded (HTTP status ${response.status})`);
    const bytes = new Uint8Array(await response.arrayBuffer());
    if (hexadecimal(await digest("SHA-256", bytes)) !== sha256) {
      throw new NetWasmHostError(`${name} is not the file this build published. Deploy all the files of one build, and `
        + "check that the server or browser did not keep an old copy.");
    }
    return bytes;
  };
}

export const isOptionalHostFile = file => optionalKinds.has(file.kind);
export const isLazyPiece = file => file.kind === "lazy-piece";

// The compiled program, and the other files. All downloads run at once.
export async function loadHostFiles(files, { compile, read }) {
  const [module, ...others] = await Promise.all([
    read(files.find(file => file.kind === "program")).then(compile),
    ...files.filter(file => file.kind !== "program" && !isLazyPiece(file)).map(async file => {
      try {
        return { file, bytes: await read(file) };
      } catch (error) {
        if (isOptionalHostFile(file)) return null;
        throw error;
      }
    }),
  ]);
  return { module, files: indexHostFiles(others) };
}

// The bytes of files, by kind and by name. A null is an optional file that could not be read.
export function indexHostFiles(read) {
  const found = read.filter(entry => entry !== null);
  return {
    byKind: new Map(found.map(({ file, bytes }) => [file.kind, bytes])),
    byName: new Map(found.map(({ file, bytes }) => [file.name, bytes])),
  };
}

function hexadecimal(buffer) {
  return [...new Uint8Array(buffer)].map(byte => byte.toString(16).padStart(2, "0")).join("");
}
