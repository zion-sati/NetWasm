// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import fs from "node:fs";
import { pathToFileURL } from "node:url";
import { openLinkedModule } from "../../NetWasm.Runtime.Tests/linked-module-host.mjs";
import { runMixedBoundary } from "./mixed-boundary-contract.mjs";

var [modulePath, manifestPath, programPath, target] = process.argv.slice(2);
var { program } = await import(pathToFileURL(programPath));
await runMixedBoundary(
  openLinkedModule,
  fs.readFileSync(modulePath),
  JSON.parse(fs.readFileSync(manifestPath, "utf8")),
  program,
  target);
console.log(`Component Model mixed boundary ${target} Node PASS`);
