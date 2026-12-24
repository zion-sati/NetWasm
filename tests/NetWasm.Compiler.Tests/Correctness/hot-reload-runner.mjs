// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// Runs a linked hot-reload build's entry, gives the running instance each patch in turn and runs the entry again.
// Prints every run's value. Usage: node hot-reload-runner.mjs <target> <module> <manifest> <input> <patch>...
import { addUnprovidedWasiImports } from "./unprovided-wasi-imports.mjs";
import { linkedCorpusProgramDependencies as host } from "./linked-corpus-runner.mjs";

const [target, modulePath, manifestPath, input, ...patches] = process.argv.slice(2);
const module = await host.compileModule(await host.readBinary(modulePath));
let program;
program = await host.instantiate({
  module,
  manifest: JSON.parse(await host.readText(manifestPath)),
  runtimeModules: addUnprovidedWasiImports(host.listImports(module), host.createRuntimeImports(
    target, () => program.instance.exports.memory, () => program.instance.exports, null), "the hot reload host"),
  reportImmediate: event => { throw new Error(`the program failed: ${JSON.stringify(event)}`); },
});
const values = [program.instance.exports.run(Number(input))];
for (const patch of patches) {
  await WebAssembly.instantiate(await host.readBinary(patch), { "netwasm.hotreload": program.instance.exports });
  values.push(program.instance.exports.run(Number(input)));
}
process.stdout.write(values.join(","));
