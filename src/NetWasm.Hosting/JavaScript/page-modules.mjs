// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { assertPlainDataObject } from "./plain-data-object.mjs";
import { bindWorkerImports } from "./worker-import-bindings.mjs";

// Accepts module namespaces (`import * as host from ...`) and plain objects. An import is a function member, or a
// function an object member holds, which a dotted name such as "Format.wrap" reaches. Every member stays, constants
// too: JSHost.ImportAsync hands the program the module itself, as .NET's browser runtime does.
export function snapshotNamespaces(value, label) {
  assertPlainDataObject(value, `${label} map`);
  const modules = new Map();
  for (const [moduleName, namespace] of Object.entries(value)) {
    if (namespace === null || typeof namespace !== "object") {
      throw new TypeError(`${label} '${moduleName}' must be a module namespace`);
    }
    const members = Object.create(null);
    for (const [name, member] of Object.entries(namespace)) {
      members[name] = member;
    }
    modules.set(moduleName, members);
  }
  return modules;
}

// The modules stay as written: a call through a dotted name reaches a class's static member, and an exported class
// stays constructible. The program calling an import says it ran; the export session reports each call.
export function bindModules(bundled, supplied, notify) {
  const modules = {};
  for (const [moduleName, members] of [...bundled, ...supplied]) {
    if (Object.hasOwn(modules, moduleName)) {
      throw new TypeError(`page module '${moduleName}' is bundled and also supplied to open()`);
    }
    const imports = bindWorkerImports(members, notify);
    modules[moduleName] = Object.freeze(Object.fromEntries(Object.entries(imports)
      .filter(([name]) => name !== "createWorkerImports")));
  }
  return Object.freeze(modules);
}
