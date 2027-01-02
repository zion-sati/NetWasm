// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { failedExecutionResult } from "./execution-result.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { bindModules, snapshotNamespaces } from "./page-modules.mjs";
import { reportUnexpectedFailure } from "./unexpected-failure.mjs";

// Loads the JavaScript modules a project gives its program. `imports` has a function for each module's name that imports
// the module. A module the run provides comes before the project's module of the same name.
export function createProjectModules(imports) {
  return async function loadProjectModules(provided) {
    const namespaces = {};
    for (const [name, load] of Object.entries(imports)) {
      if (Object.hasOwn(provided, name)) continue;
      try {
        namespaces[name] = await load();
      } catch (cause) {
        // A module written for a page often fails here: Node.js has no document.
        throw new NetWasmHostError(`The JavaScript module '${name}' could not be loaded: ${cause}`, { cause });
      }
    }
    // A command has nobody to notify.
    const bound = bindModules(snapshotNamespaces(namespaces, "project module"), [], () => {});
    return Object.freeze({ ...bound, ...provided });
  };
}

// Runs a deployment as `strategy` does, with the modules `loadModules` adds to those the run provides.
export function withProjectModules(strategy, loadModules) {
  return Object.freeze(async function executeWithProjectModules({ prepareInterop, ...execution }) {
    const interop = prepareInterop({});
    let modules;
    try {
      modules = await loadModules(interop.modules);
    } catch (cause) {
      reportUnexpectedFailure("host.modules", cause);
      return failedExecutionResult("hostFailure", "instantiation", "host.modules",
        "The execution host could not load the project's JavaScript modules.", cause);
    }
    return strategy({ ...execution, prepareInterop: () => ({ ...interop, modules }) });
  });
}
