// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { resolveGlobalJavaScriptImport, resolveJavaScriptImport } from "./javascript-import-resolver.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

// A module of the app's, whose functions a [WasmImportLinkage] import or a native archive calls unchanged.
export function hostModule(modules, module) {
  if (!Object.hasOwn(modules, module)) throw new NetWasmHostError(`missing host module ${module}`);
  return modules[module];
}

// The JavaScript function a [JSImport] calls, found once, when the host starts. `observe` is told of each call, or is
// undefined.
export function hostFunction(modules, module, name, observe) {
  const service = resolveJavaScriptImport(hostModule(modules, module), name);
  if (service === null) throw new NetWasmHostError(`missing host service ${module}.${name}`);
  if (observe === undefined) return service;
  return (...values) => {
    observe();
    return service(...values);
  };
}

// The global function an import without a module names, as "globalThis.<path>".
export function globalFunction(name) {
  const service = resolveGlobalJavaScriptImport(name);
  if (service === null) throw new NetWasmHostError(`missing global function ${name}`);
  return service;
}
