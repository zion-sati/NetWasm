// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Runs a linked hot-reload build's entry, after a load patch that brings the module to a newer build where there is one, gives the running instance each patch in turn, has its update handlers run and
// runs the entry again.
// Prints every run's value. A patch with a + before its path reaches the program at its first look at the clock in the run after it, as
// one does that comes while a call waits.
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
// The runtime reads the environment each time it is readied. That happens once in a program, whichever patches it takes.
let starts = 0;
const counted = imports => {
  const environment = Object.keys(imports).find(name => name.includes("wasi:cli/environment@"));
  const read = imports[environment]["get-environment"];
  return { ...imports, [environment]: { ...imports[environment], "get-environment": (...values) => { starts++; return read(...values); } } };
};
let waiting = null;
const interrupted = imports => {
  const clock = Object.keys(imports).find(name => name.includes("wasi:clocks/monotonic-clock@"));
  if (clock === undefined) return imports;
  const now = imports[clock].now;
  const takePatch = () => {
    if (waiting === null) return;
    const patch = new WebAssembly.Module(waiting);
    waiting = null;
    new WebAssembly.Instance(patch, { "netwasm.hotreload": program.instance.exports });
  };
  return { ...imports, [clock]: { ...imports[clock], now: () => { takePatch(); return now(); } } };
};
// A host learns of the program's memory once the program and its load patch are in place: neither may run anything that calls it.
let memory = () => { throw new Error("the program's code ran before its host had the memory"); };
program = await host.instantiate({
  module,
  manifest: JSON.parse(await host.readText(manifestPath)),
  runtimeModules: interrupted(counted(addUnprovidedWasiImports(host.listImports(module), host.createRuntimeImports(
    target, () => memory(), () => program.instance.exports, names), "the hot reload host"))),
  // A raw module takes its type names from its host.
  symbolFiles: { typeNames: names?.bytes },
  reportImmediate: event => { throw new Error(`the program failed: ${JSON.stringify(event)}`); },
});
const apply = async path => WebAssembly.instantiate(await host.readBinary(path), { "netwasm.hotreload": program.instance.exports });
if (loadPatchPath !== "") await apply(loadPatchPath);
memory = () => program.instance.exports.memory;
// The program has no event loop to read its symbols by itself.
if (symbolsPath !== "")
  registerStackTraceSymbols(program.instance.exports, program.instance.exports.memory, parseStackTraceSymbols(await host.readBinary(symbolsPath)), { target });
const values = [program.instance.exports.run(Number(input))];
for (const patch of patches) {
  if (patch.startsWith("+")) waiting = await host.readBinary(patch.slice(1));
  else {
    await apply(patch);
    program.instance.exports["netwasm.hotreload.updated"]?.();
  }
  values.push(program.instance.exports.run(Number(input)));
  if (waiting !== null) throw new Error("the program ran without a look at the clock");
}
if (starts !== 1) throw new Error(`the program readied its runtime ${starts} times`);
process.stdout.write(values.join(","));
