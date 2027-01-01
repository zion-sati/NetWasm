// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createHostInstance } from "../../src/NetWasm.Hosting/JavaScript/host-instance.mjs";
import { interopHandles } from "../../src/NetWasm.Hosting/JavaScript/host-interop-handles.mjs";
import { endProgram } from "../../src/NetWasm.Hosting/JavaScript/host-program-end.mjs";
import { readSymbols } from "../../src/NetWasm.Hosting/JavaScript/host-symbol-files.mjs";

const hostModule = "netwasm.host.v1";

// What the generator writes for a program without JavaScript interop: only the runtime calls its host.
export function createProgramWithoutInterop(manifest) {
  // CoreLib's own, by which a raw module takes its type names, is a call of the runtime's.
  const isRuntimes = ({ module, name }) => module === hostModule && name === "symbols_read";
  const converted = [...manifest.imports.filter(value => !isRuntimes(value)), ...manifest.exports, ...manifest.callbacks ?? []];
  if (converted.length !== 0)
    throw new TypeError(`A program with JavaScript interop needs its generated host: ${JSON.stringify(converted[0])}`);
  return Object.freeze({
    stringLengthOffset: manifest.targetLayout.stringLengthOffset,
    stringDataOffset: manifest.targetLayout.stringDataOffset,
    createImports: (host, { services }) => ({
      [hostModule]: { ...services, raise_terminal_exception: endProgram(host.reporter, host.halt), symbols_read: readSymbols(host) },
    }),
    createWasiImports: (host, wasi) => wasi.createImports(host),
    createExports: () => ({}),
  });
}

// Opens a module the compiler and the linker made, with no SDK build, in the instance every generated host has. The test
// gives the imports WASI would answer and calls the module's functions itself, so no session runs. `turn` is what runs
// after each call into the module, such as its event loop. `wasi` replaces those imports with a link that also takes the
// instance, as a raw adapter's does.
// `program` is the generated host of a program with JavaScript interop, written to take its WASI imports from its caller.
export async function openLinkedModule({
  module,
  manifest,
  program = createProgramWithoutInterop(manifest),
  runtimeModules,
  wasi = { createImports: () => runtimeModules, bindInstance() {} },
  consumerModules = {},
  reportImmediate = event => console.error("Managed exception:", event),
  symbolFiles,
  turn = () => {},
}) {
  let host;
  const instance = createHostInstance({
    ...program,
    // Its name depends on what linked the module: a component's has another.
    memoryExport: WebAssembly.Module.exports(module).find(({ kind }) => kind === "memory")?.name,
    createImports(created, services) {
      host = created;
      return program.createImports(created, services);
    },
  }, {
    modules: consumerModules,
    wasi,
    lifetime: {
      assertAvailable() {},
      assertAsyncDeliveryAvailable() {},
      observeAsyncCompletion(error) {
        if (error !== undefined) throw error;
        turn();
      },
      observeAsyncFailure(error) { throw error; },
      turn,
    },
    output: { reportImmediate, reportEnriched() {} },
    loadArtifacts: async () => null,
    stackTraceSymbols: [],
    symbolFiles,
  });
  const running = await WebAssembly.instantiate(module, instance.imports);
  wasi.bindInstance(running);
  const { exports } = instance.bindInstance(running);
  return Object.freeze({ instance: running, exports, handles: interopHandles(host), dispose: () => instance.close() });
}
