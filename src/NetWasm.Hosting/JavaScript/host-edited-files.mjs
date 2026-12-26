// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files of a program that takes edits. An edit can add types, so the names of its types are read again after one: an
// exception of an added type is then reported by name.

import { loadHostFiles } from "./host-files.mjs";
import { readTypeSymbols } from "./symbol-sidecar-reader.mjs";

const isNames = file => file.kind === "type-names";

// `listFiles` gives the files a site has now, and `onEdit` calls a function before each edit is applied, which waits for it.
export function createEditedFileLoader({ listFiles, onEdit }) {
  // The names of the newest build, with the digest of their file.
  let digest = null;
  let newest = readNothing();
  let reread = async () => {};
  const names = { get buildId() { return newest.buildId; }, get types() { return newest.types; } };
  onEdit(() => reread());

  return async function loadEditedFiles(files, { baseUrl, compile, read }) {
    const loaded = await loadHostFiles(files, { compile, read });
    const bytes = loaded.files.byKind.get("type-names");
    // A build without type names has none after an edit either.
    if (bytes === undefined) return loaded;
    newest = readTypeSymbols(bytes);
    digest = files.find(isNames).sha256;
    reread = async () => {
      try {
        const file = (await listFiles(baseUrl)).find(isNames);
        if (file.sha256 === digest) return;
        newest = readTypeSymbols(await read(file));
        digest = file.sha256;
      } catch {
        // The names are optional: without them an added type reads as type#<id>, and the edit goes on.
      }
    };
    return { ...loaded, files: { ...loaded.files, byKind: new Map(loaded.files.byKind).set("type-names", names) } };
  };
}

function readNothing() {
  return { buildId: null, types: new Map() };
}
