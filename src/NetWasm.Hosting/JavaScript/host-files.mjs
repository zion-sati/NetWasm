// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The published files of a generated host. The generated open() module lists them, with the digests of its build:
// { name, kind, sha256 }, where a kind is "program", "type-names", "stack-trace-names", "time-zones" or "lazy-piece". A
// program starts from all but its pieces, which it asks for later.

// A program without them runs on: names read as type#<id>, and frames as method#<id>.
const optionalKinds = new Set(["type-names", "stack-trace-names"]);

// Reads a file beside `baseUrl`, with the query its reader gave it. `download` checks that it is the one the build published.
export function createHostFileReader({ baseUrl, download }) {
  return async ({ name, sha256, query = "" }) =>
    download({ name, sha256, url: new URL(encodeURIComponent(name) + query, baseUrl).href });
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
