// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { readdir, readFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";

const hostPath = "/tests/NetWasm.Runtime.Tests/linked-module-host.mjs";
const hostingFolder = "/src/NetWasm.Hosting/JavaScript/";
const repository = new URL("../..", import.meta.url);

// Adds the linked module host and the hosting sources to a page server's files, at their paths in the repository, which
// their imports of each other need. A program with JavaScript interop has its generated host too, at /program.mjs. Gives
// the linked module host's URL.
export async function addLinkedModuleHost(files, programPath) {
  const names = await readdir(new URL(`.${hostingFolder}`, repository));
  const paths = names.filter(name => name.endsWith(".mjs") && !name.endsWith(".test.mjs")).map(name => hostingFolder + name);
  await Promise.all([hostPath, ...paths].map(async path => {
    files[path] = ["text/javascript", await readFile(new URL(`.${path}`, repository))];
  }));
  if (programPath !== undefined) {
    const program = await readFile(programPath, "utf8");
    files["/program.mjs"] = ["text/javascript", program.replaceAll(fileURLToPath(repository), "/")];
  }
  return hostPath;
}
