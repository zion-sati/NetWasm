// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The host of a command program in a browser page or worker.

import { compileModule, digest, webFetch } from "./browser-web-platform.mjs";
import { createHostCommandFactory } from "./host-command.mjs";

export const createHostCommand = createHostCommandFactory({
  compile: compileModule,
  digest,
  fetch: webFetch,
});
