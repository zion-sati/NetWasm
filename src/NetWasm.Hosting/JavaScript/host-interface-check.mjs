// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Whether a compiled module is one its host was written for. The build puts one id in both. It stands for the program's
// imports and exports, so an edit that changes neither keeps it.

import { NetWasmHostError } from "./managed-errors.mjs";

const sectionName = "netwasm.interface";

export function assertSameInterface(module, { interfaceId }) {
  const [section] = WebAssembly.Module.customSections(module, sectionName);
  if (section === undefined) {
    throw new NetWasmHostError(`The WebAssembly module has no ${sectionName} section. If a tool changed the module after `
      + "the build, have it keep the custom sections.");
  }
  if (new TextDecoder().decode(section) !== interfaceId) {
    throw new NetWasmHostError("The WebAssembly module and its JavaScript host come from different builds. Deploy all the "
      + "files of one build, and check that the server or browser did not keep an old copy.");
  }
}
