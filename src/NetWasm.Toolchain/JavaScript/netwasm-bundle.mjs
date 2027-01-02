#!/usr/bin/env node
// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { existsSync } from "node:fs";
import { mkdir, writeFile } from "node:fs/promises";
import { dirname, isAbsolute } from "node:path";
import { fileURLToPath } from "node:url";

import { rolldown } from "rolldown";

// The SDK's entries import every file by its file: URL, and rolldown keeps a
// URL it cannot resolve as an external import, which would ship the build
// machine's path in the bundle. A missing file fails the bundle instead, as a
// missing relative or absolute import does.
const fileUrls = {
  name: "netwasm-file-urls",
  resolveId(source, importer) {
    if (!source.startsWith("file:")) return null;
    const path = fileURLToPath(source);
    if (!existsSync(path)) {
      throw new Error(`NW-BUNDLE-003: ${importer ?? "the entry"} imports ${path}, which does not exist`);
    }
    return path;
  },
};

const arguments_ = process.argv.slice(2);
const command = readInvocation(arguments_);
if (command === null) {
  process.stderr.write("NW-BUNDLE-001: invalid bundler invocation\n");
  process.exitCode = 2;
} else {
  try {
    await command();
  } catch (error) {
    process.stderr.write(`NW-BUNDLE-002: bundling failed: ${describe(error)}\n`);
    process.exitCode = 1;
  }
}

// The first line of each error, without terminal colours: rolldown reports
// every unresolved import of a build as one error.
function describe(error) {
  const errors = Array.isArray(error?.errors) && error.errors.length !== 0 ? error.errors : [error];
  return errors.map(value => String(value?.message ?? value).replace(/\u001b\[[0-9;]*m/gu, "").split("\n")[0].trim())
    .join("; ");
}

function readInvocation(values) {
  if (values[0] === "bundle"
      && values.length === 8
      && values[2] === "--output"
      && values[4] === "--platform"
      && ["browser", "node"].includes(values[5])
      && values[6] === "--minify"
      && ["true", "false"].includes(values[7])
      && isAbsolute(values[1])
      && isAbsolute(values[3])) {
    return () => bundle(values[1], values[3], values[5], values[7] === "true");
  }
  return null;
}

async function bundle(input, output, platform, minify) {
  const build = await rolldown({
    // Region comments name each source by its path on the build machine.
    experimental: { attachDebugInfo: "none" },
    external: id => platform === "node" && id.startsWith("node:"),
    input,
    platform,
    plugins: [fileUrls],
    treeshake: true,
  });
  try {
    const generated = await build.generate({
      codeSplitting: false,
      format: "esm",
      minify,
      sourcemap: false,
    });
    if (generated.output.length !== 1
        || generated.output[0].type !== "chunk"
        || generated.output[0].isEntry !== true) {
      throw new Error("bundler did not produce one entry chunk");
    }
    await mkdir(dirname(output), { recursive: true });
    await writeFile(output, generated.output[0].code, "utf8");
    // The files the bundle read, so a build can tell when bundling again would write the same.
    // Rolldown's own modules start with a NUL; any other kind of module leaves no list.
    const ids = generated.output[0].moduleIds;
    if (ids.every(id => isAbsolute(id) || id.startsWith("\0"))) {
      await writeFile(`${output}.inputs.json`, JSON.stringify(ids.filter(id => isAbsolute(id))), "utf8");
    }
  } finally {
    await build.close();
  }
}
