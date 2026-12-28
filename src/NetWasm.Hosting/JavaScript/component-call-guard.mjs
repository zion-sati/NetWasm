// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError } from "./managed-errors.mjs";

// Refuses to call a component while it waits for a function of the host's. The component's core modules reach the host
// through their imports alone, so guarding those covers a provider's functions and also the constructor, methods, static
// functions and disposal of its resources.
export function createComponentCallGuard() {
  // The import the component waits for: the one it called, not those the glue code calls inside it.
  let serving;
  const guard = (name, call) => (...given) => {
    if (serving !== undefined) return call(...given);
    serving = name;
    try { return call(...given); } finally { serving = undefined; }
  };
  const guardModule = (module, members) => Object.fromEntries(Object.entries(members).map(([name, member]) =>
    [name, typeof member === "function" ? guard(`${module}.${name}`, member) : member]));

  return Object.freeze({
    assertCallable() {
      if (serving !== undefined) {
        throw new NetWasmHostError(`the program cannot be called while it waits for ${serving}`);
      }
    },
    instantiateCore: (instantiate = WebAssembly.instantiate) => (module, imports = {}) => instantiate(module,
      Object.fromEntries(Object.entries(imports).map(([name, members]) => [name, guardModule(name, members)]))),
  });
}
