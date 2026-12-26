// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The host of a command program in a browser page or worker.

import { webPlatform } from "./browser-web-platform.mjs";
import { createHostCommandFactory } from "./host-command.mjs";

export const createHostCommand = createHostCommandFactory({
  compile: webPlatform.compileCoreModule,
  digest: webPlatform.digest,
  fetch: webPlatform.fetch,
});
