// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host in a browser page.

import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { webPlatform } from "./browser-web-platform.mjs";

export const createHostPage = createHostPageFactory({
  compile: webPlatform.compileCoreModule,
  digest: webPlatform.digest,
  fetch: webPlatform.fetch,
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});
