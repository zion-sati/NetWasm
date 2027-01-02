// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Runs a build of RelaxedSimd.cs, a plain core module, in the engines named, and prints a line for each.
// usage: run-engines.mjs <module.wasm> <wasmtime|node|chromium|firefox|webkit>...
// An engine that does not validate a relaxed SIMD instruction is skipped by name when the module needs it. The browsers
// need Playwright: PLAYWRIGHT_MODULE names its index.mjs when it is not resolvable from here.
import { execFileSync } from "node:child_process";
import { readFileSync } from "node:fs";

const [modulePath, ...engines] = process.argv.slice(2);
const browsers = ["chromium", "firefox", "webkit"];
if (!modulePath || engines.length === 0 || engines.some(name => !["wasmtime", "node", ...browsers].includes(name)))
  throw new Error("usage: run-engines.mjs <module.wasm> <wasmtime|node|chromium|firefox|webkit>...");

// (module (func (param v128 v128 v128) (result v128) local.get 0 local.get 1 local.get 2 f32x4.relaxed_madd))
const probe = Uint8Array.from([0, 97, 115, 109, 1, 0, 0, 0, 1, 8, 1, 96, 3, 123, 123, 123, 1, 123, 3, 2, 1, 0, 10, 13, 1, 11,
  0, 32, 0, 32, 1, 32, 2, 253, 133, 2, 11]);
const module = readFileSync(modulePath);

// Runs in Node.js and, as source text, in a page: null when the engine has no relaxed SIMD and does not take the module.
async function evaluate([probeBytes, moduleBytes]) {
  const bytes = Uint8Array.from(moduleBytes);
  if (!WebAssembly.validate(Uint8Array.from(probeBytes)) && !WebAssembly.validate(bytes)) return null;
  const { instance } = await WebAssembly.instantiate(bytes,
    { "cm32p2|netwasm:runtime/random@1": { "get-random-u64": () => 0n } });
  instance.exports.cm32p2_initialize?.();
  return [instance.exports["cm32p2||failures"](), instance.exports["cm32p2||choices"]()];
}

function wasmtime() {
  try {
    return ["failures", "choices"].map(name => Number(execFileSync("wasmtime", ["run", "-W", "unknown-imports-default=y", "--invoke",
      `cm32p2||${name}`, modulePath],
      { encoding: "utf8", stdio: ["ignore", "pipe", "pipe"] })));
  } catch (error) {
    if (!String(error.stderr).includes("relaxed SIMD support is not enabled")) throw error;
    return null;
  }
}

async function browser(name) {
  const playwright = await import(process.env.PLAYWRIGHT_MODULE ?? "playwright");
  const instance = await playwright[name].launch({ headless: true });
  try {
    const page = await instance.newPage();
    return [await page.evaluate(evaluate, [[...probe], [...module]]), instance.version()];
  } finally {
    await instance.close();
  }
}

for (const name of engines) {
  let version = name === "node" ? process.version
    : name === "wasmtime" ? execFileSync("wasmtime", ["--version"], { encoding: "utf8" }).trim().replace(/^wasmtime /, "") : "";
  let result;
  if (name === "wasmtime") result = wasmtime();
  else if (name === "node") result = await evaluate([probe, module]);
  else [result, version] = await browser(name);
  if (result === null) {
    console.log(`${name} ${version}: SKIP, no relaxed SIMD`);
    continue;
  }
  const [failures, choices] = result;
  console.log(`${name} ${version}: ${failures === 0 ? "PASS" : "FAIL"} failures=0x${failures.toString(16)} choices=0x${choices.toString(16)}`);
  if (failures !== 0) process.exitCode = 1;
}
