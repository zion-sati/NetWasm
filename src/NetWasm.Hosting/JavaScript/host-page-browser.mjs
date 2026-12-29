// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host in a browser page.

import { compileModule } from "./browser-module-compiler.mjs";
import { createIntegrityDownload } from "./host-file-integrity.mjs";
import { createHostPageFactory } from "./host-page.mjs";

export const createHostPage = createHostPageFactory({
  compile: compileModule,
  createDownload: createIntegrityDownload,
  fetch: (input, init) => globalThis.fetch(input, init),
});
