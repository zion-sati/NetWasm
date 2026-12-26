// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Whether a build changed a site, by its files' contents: a build writes files again that say the same.

import { createHash } from "node:crypto";
import { readFile, stat } from "node:fs/promises";

// The contents of a site's files: for each path its file, and a digest, null for one that cannot be read. A file whose time and size are those of `before` is not read again.
export async function readContents(files, before = new Map()) {
  return new Map(await Promise.all([...files].map(async ([path, file]) => {
    try {
      const { mtimeMs, size } = await stat(file);
      const known = before.get(path);
      if (known?.file === file && known.mtimeMs === mtimeMs && known.size === size) return [path, known];
      return [path, { file, mtimeMs, size, digest: createHash("sha256").update(await readFile(file)).digest("hex") }];
    } catch {
      return [path, { file, digest: null }];
    }
  })));
}

export const haveChanged = (before, after) => before.size !== after.size
  || [...after].some(([path, { digest }]) => before.get(path)?.digest !== digest);
