// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { readdir, readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";

export async function addRuntimeCompatibilityModules(files, adapterPath) {
  if (files === null || typeof files !== "object" || Array.isArray(files)) {
    throw new TypeError("runtime compatibility file map is required");
  }
  if (typeof adapterPath !== "string" || adapterPath.length === 0) {
    throw new TypeError("runtime compatibility adapter path is required");
  }

  const runtimeRoot = dirname(resolve(adapterPath));
  const hostingRoot = resolve(runtimeRoot, "../NetWasm.Hosting/JavaScript");
  await Promise.all([
    addModules(files, "/runtime/", runtimeRoot),
    addModules(files, "/NetWasm.Hosting/JavaScript/", hostingRoot),
  ]);
  return "/runtime/browser-host.mjs";
}

async function addModules(files, urlRoot, sourceRoot) {
  const entries = await readdir(sourceRoot, { withFileTypes: true });
  await Promise.all(entries
    .filter(entry => entry.isFile()
      && entry.name.endsWith(".mjs")
      && !entry.name.endsWith(".test.mjs"))
    .map(async entry => {
      files[`${urlRoot}${entry.name}`] = [
        "text/javascript",
        await readFile(resolve(sourceRoot, entry.name)),
      ];
    }));
}
