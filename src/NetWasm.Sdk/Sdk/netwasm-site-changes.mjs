// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// What a build changed of a site, by its files' contents: a build writes files again that say the same.

import { createHash } from "node:crypto";
import { readFile, stat } from "node:fs/promises";
import { posix } from "node:path";

// Beside a hot-reload build's module, when a program that runs the build before can take the edit.
const patchSuffix = ".patch.wasm";
// What a build says about its module, which a page reads only as the program starts.
const describesModule = [".type-symbols", ".method-symbols"];

// What a build says about its site, which a page reads as it opens a program.
const describesSite = ["deployment.json", "startup.json"];

// What a build says about the program's exports and imports, and in it what only their TypeScript types are made of. The C#
// compiler states what may be null for a type or for its members, so an edit that adds a method can change that of the others.
const describesExports = "interop.json";
const describesNull = ["nonNullableParameters", "nonNullableResult"];

export const patchFile = program => program + patchSuffix;

const whatPagesUse = (path, content) => posix.basename(path) === describesExports
  ? JSON.stringify(JSON.parse(content), (name, value) => describesNull.includes(name) ? undefined : value)
  : content;

// The contents of a site's files, as far as a page uses them: for each path its file, and a digest, null for one that cannot be
// read. A file whose time and size are those of `before` is not read again.
export async function readContents(files, before = new Map()) {
  return new Map(await Promise.all([...files].map(async ([path, file]) => {
    try {
      const { mtimeMs, size } = await stat(file);
      const known = before.get(path);
      if (known?.file === file && known.mtimeMs === mtimeMs && known.size === size) return [path, known];
      return [path, { file, mtimeMs, size, digest: createHash("sha256").update(whatPagesUse(path, await readFile(file))).digest("hex") }];
    } catch {
      return [path, { file, digest: null }];
    }
  })));
}

// The paths of the programs whose patches bring a running page from `before` to `after`: none when nothing changed, and
// null when something else did, which only a page that loads again sees.
export async function findPatchedPrograms(before, after) {
  const changed = [...new Set([...before.keys(), ...after.keys()])]
    .filter(path => before.get(path)?.digest !== after.get(path)?.digest);
  const programs = [];
  for (const path of changed.filter(path => path.endsWith(".wasm") && after.has(path))) {
    if (await stat(patchFile(after.get(path).file)).then(info => info.isFile(), () => false)) programs.push(path);
  }
  const covered = new Set(programs.flatMap(program => [program, ...describesModule.map(suffix => program + suffix),
    ...describesSite.map(name => posix.join(posix.dirname(program), name))]));
  return changed.every(path => covered.has(path)) ? programs : null;
}
