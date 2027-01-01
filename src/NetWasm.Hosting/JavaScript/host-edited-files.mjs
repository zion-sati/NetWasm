// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files of a program that takes edits. An edit can add types, but it leaves the numbers of the others as they were. So the
// names are read again only once an exception has a type without one: the file may be large, and every edit that moves a line
// changes it.

import { loadHostFiles } from "./host-files.mjs";
import { readTypeSymbols } from "./symbol-sidecar-reader.mjs";

const isNames = file => file.kind === "type-names";
const isProgram = file => file.kind === "program";

const noneAdded = Promise.resolve(null);

// After an edit the site has the module of an earlier build, and the development server's script brings a program that starts
// from it to the newest one. The server answers a request for that module only where the host says that it knows.
const askForEarlierModule = file => ({ ...file, query: "?load-patch" });

// `listFiles` gives the files a site has now, `onEdit` calls a function before each edit is applied, and `takesLoadPatch` tells
// whether the script can bring a program to the newest build.
export function createEditedFileLoader({ listFiles, onEdit, takesLoadPatch }) {
  // The names with those of the types that edits added, read once for all of the edits until then, or null.
  let added = noneAdded;
  onEdit(() => { added = null; });

  return async function loadEditedFiles(files, { baseUrl, compile, read }) {
    const program = files.find(isProgram);
    const load = named => loadHostFiles(named, { compile, read });
    let started = files;
    const loaded = await takesLoadPatch(program.name)
      ? await load(files.map(file => file === program ? askForEarlierModule(file) : file))
      // The server may first build the module whole, which is then not the one this page's files name.
      : await load(files).catch(async () => load(started = await listFiles(baseUrl).catch(() => files)));
    // A build without type names has none after an edit either.
    if (!started.some(isNames)) return loaded;
    const module = started.find(isProgram).sha256;
    const readNames = async () => {
      try {
        const site = await listFiles(baseUrl);
        // Another module numbers its types anew, and this page is about to load again.
        if (site.find(isProgram).sha256 !== module) return null;
        const file = site.find(isNames);
        const bytes = await read(file);
        return { file, bytes, types: readTypeSymbols(bytes).types };
      } catch {
        // The names are optional: without them a type reads as type#<id>.
        return null;
      }
    };
    const { byKind, byName } = loaded.files;
    if (!byKind.has("type-names")) {
      // An edit since the page listed its files has replaced them.
      const newest = await readNames();
      if (newest === null) return loaded;
      byKind.set("type-names", newest.bytes);
      byName.set(newest.file.name, newest.bytes);
    }
    const bytes = byKind.get("type-names");
    const names = Object.freeze({
      ...readTypeSymbols(bytes),
      // The program may ask for the file itself.
      bytes,
      findAddedType: async typeId => (await (added ??= readNames()))?.types.get(typeId),
    });
    return { ...loaded, files: { byName, byKind: new Map(byKind).set("type-names", names) } };
  };
}
