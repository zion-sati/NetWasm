// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host of a hot-reload build in a browser page or worker.

import { compileModule } from "./browser-module-compiler.mjs";
import { createDigestDownload } from "./host-file-digest.mjs";
import { browserEdits } from "./browser-edits.mjs";
import { createEditedFileLoader } from "./host-edited-files.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { webPlatform } from "./browser-web-platform.mjs";

export const createHostPage = createHostPageFactory({
  compile: compileModule,
  createDownload: createDigestDownload(webPlatform.digest),
  fetch: webPlatform.fetch,
  loadFiles: createEditedFileLoader(browserEdits),
});
