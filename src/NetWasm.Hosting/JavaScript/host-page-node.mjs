// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host that Node.js code imports.

import { createDigestDownload } from "./host-file-digest.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { nodePlatform } from "./node-web-platform.mjs";

export const createHostPage = createHostPageFactory({
  compile: nodePlatform.compileCoreModule,
  createDownload: createDigestDownload(nodePlatform.digest),
  fetch: nodePlatform.fetch,
});
