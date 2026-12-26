// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The classes of a module the app gives open() or createHost().

import { NetWasmHostError } from "./managed-errors.mjs";

export function suppliedClass(modules, module, name) {
  const found = Object.hasOwn(modules, module) ? modules[module]?.[name] : undefined;
  if (typeof found !== "function") throw new NetWasmHostError(`modules["${module}"] has no class ${name}`);
  return found;
}
