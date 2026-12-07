// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Publishes the islands page three ways, for measure.mjs:
//
//   out/split     one build, each island a piece (NetWasmCodeSplitting, the project's default)
//   out/unsplit   the same build without code splitting: one module, for checking the results match
//   out/separate  three separately built applications, one per island, on the same page
//
//   node publish.mjs [configuration]

import { spawnSync } from "node:child_process";
import { copyFile, mkdir, rm } from "node:fs/promises";
import { join } from "node:path";

const configuration = process.argv[2] ?? "Release";
const here = import.meta.dirname;
const out = join(here, "out");

function publish(project, output, ...properties) {
  const result = spawnSync("dotnet", ["publish", project, "-c", configuration, "-o", output, ...properties],
    { cwd: here, stdio: "inherit", shell: false });
  if (result.status !== 0) throw new Error(`dotnet publish ${project} failed`);
}

await rm(out, { recursive: true, force: true });
publish("IslandsSample.csproj", join(out, "split"));
publish("IslandsSample.csproj", join(out, "unsplit"), "-p:NetWasmCodeSplitting=false");
for (const [island, project] of [["table", "IslandTable"], ["search", "IslandSearch"], ["form", "IslandForm"]]) {
  publish(join("separate", project, `${project}.csproj`), join(out, "separate", island));
}
const separate = join(out, "separate");
await mkdir(separate, { recursive: true });
for (const file of ["index.html", "app.mjs", "bench-probe.mjs"]) await copyFile(join(here, file), join(separate, file));
await copyFile(join(here, "host-separate.mjs"), join(separate, "islands-host.mjs"));
console.log(`Published ${join(out, "split")}, ${join(out, "unsplit")} and ${separate}.`);
