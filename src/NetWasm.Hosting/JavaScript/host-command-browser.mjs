// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The host of a command program in a browser page or worker.

import { compileModule } from "./browser-module-compiler.mjs";
import { createIntegrityDownload } from "./host-file-integrity.mjs";
import { createHostCommandFactory } from "./host-command.mjs";

export const createHostCommand = createHostCommandFactory({
  compile: compileModule,
  createDownload: createIntegrityDownload,
  fetch: (input, init) => globalThis.fetch(input, init),
});
