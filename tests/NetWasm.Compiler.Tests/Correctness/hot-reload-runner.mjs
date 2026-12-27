// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Runs a linked hot-reload build's entry, after a load patch that brings the module to a newer build where there is one, gives the running instance each patch in turn, has its update handlers run and
// runs the entry again.
// Prints every run's value.
// Usage: node hot-reload-runner.mjs <target> <module> <manifest> <method symbols, or nothing> <type symbols, or nothing> <load patch, or nothing> <input>
//   <patch>...
import { basename } from "node:path";
import { parseStackTraceSymbols } from "../../../src/NetWasm.Hosting/JavaScript/stack-trace-symbol-reader.mjs";
import { registerStackTraceSymbols } from "../../NetWasm.Runtime.Tests/stack-trace-symbol-registrar.mjs";
import { addUnprovidedWasiImports } from "./unprovided-wasi-imports.mjs";
import { linkedCorpusProgramDependencies as host } from "./linked-corpus-runner.mjs";

const [target, modulePath, manifestPath, symbolsPath, namesPath, loadPatchPath, input, ...patches] = process.argv.slice(2);
// The program opens it by its own name.
const names = namesPath === "" ? null : { fileName: basename(namesPath), bytes: await host.readBinary(namesPath) };
const module = await host.compileModule(await host.readBinary(modulePath));
let program;
program = await host.instantiate({
  module,
  manifest: JSON.parse(await host.readText(manifestPath)),
  runtimeModules: addUnprovidedWasiImports(host.listImports(module), host.createRuntimeImports(
    target, () => program.instance.exports.memory, () => program.instance.exports, names), "the hot reload host"),
  reportImmediate: event => { throw new Error(`the program failed: ${JSON.stringify(event)}`); },
});
const apply = async path => WebAssembly.instantiate(await host.readBinary(path), { "netwasm.hotreload": program.instance.exports });
if (loadPatchPath !== "") await apply(loadPatchPath);
// The program has no event loop to read its symbols by itself.
if (symbolsPath !== "")
  registerStackTraceSymbols(program.instance.exports, program.instance.exports.memory, parseStackTraceSymbols(await host.readBinary(symbolsPath)), { target });
const values = [program.instance.exports.run(Number(input))];
for (const patch of patches) {
  await apply(patch);
  program.instance.exports["netwasm.hotreload.updated"]?.();
  values.push(program.instance.exports.run(Number(input)));
}
process.stdout.write(values.join(","));
