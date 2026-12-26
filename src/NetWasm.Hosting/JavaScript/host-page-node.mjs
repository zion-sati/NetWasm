// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host that Node.js code imports.

import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { nodePlatform } from "./node-web-platform.mjs";

export const createHostPage = createHostPageFactory({
  compile: nodePlatform.compileCoreModule,
  digest: nodePlatform.digest,
  fetch: nodePlatform.fetch,
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});
