// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host in a browser page.

import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { compileModule, digest, webFetch } from "./browser-web-platform.mjs";

export const createHostPage = createHostPageFactory({
  compile: compileModule,
  digest,
  fetch: webFetch,
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});
