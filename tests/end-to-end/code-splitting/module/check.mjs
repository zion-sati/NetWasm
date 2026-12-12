// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Code splitting in a Node.js JavaScript module (OutputType JsModule, NetWasmJavaScriptHosts node), run by
// run_code_splitting.py: the command's results through open(), a piece read only when the program first uses it, and
// a piece that cannot be read failing its load, which a later call retries.
// Usage: node check.mjs <publish directory> <true|false: whether the build splits>
import assert from "node:assert/strict";
import { readFile, rename } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

const [publish, splitText] = process.argv.slice(2);
const split = splitText === "true";
const reports = (made, scaled) =>
  `area=16;describe=report Quarterly 2026;perimeter=16;scaled=${scaled};fail=4:report 4;boxes=10000;guard=9;made=${made}`;

const manifest = JSON.parse(await readFile(join(publish, "deployment.json"), "utf8"));
const pieces = manifest.artifacts.filter(artifact => artifact.role === "lazy-piece")
  .map(artifact => artifact.relativePath).sort();
assert.deepEqual(pieces, split ? ["NodeSplitModule.editor.lazy.wasm", "NodeSplitModule.reports.lazy.wasm"] : []);

const { open } = await import(pathToFileURL(join(publish, "NodeSplitModule.node.mjs")).href);
const app = await open();
try {
  assert.equal(app.IsSplit(), split);
  assert.equal(app.MainWork(10), 135);
  // With the editor's piece hidden, the reports still load: the editor's piece is not read before its first use.
  const editor = join(publish, pieces[0] ?? "");
  if (split) await rename(editor, editor + ".hidden");
  assert.equal(await app.OpenReports(4), reports(1, 13));
  assert.equal(await app.OpenReports(4), reports(2, 14));
  if (split) {
    // The editor's first use fails while its piece cannot be read, and succeeds once it can.
    await assert.rejects(app.OpenEditor("hello world hello"));
    await rename(editor + ".hidden", editor);
  }
  assert.deepEqual(await Promise.all([app.OpenEditor("hello world hello"), app.OpenEditor("again")]), [217, 305]);
} finally {
  await app.close();
}
console.log("passed");
