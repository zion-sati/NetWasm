// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host of a hot-reload build in a browser page or worker.

import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { browserEdits } from "./browser-edits.mjs";
import { createEditedFileLoader } from "./host-edited-files.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { webPlatform } from "./browser-web-platform.mjs";

export const createHostPage = createHostPageFactory({
  compile: webPlatform.compileCoreModule,
  digest: webPlatform.digest,
  fetch: webPlatform.fetch,
  loadFiles: createEditedFileLoader(browserEdits),
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});
