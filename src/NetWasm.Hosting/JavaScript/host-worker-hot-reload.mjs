// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The entry of a generated host of a hot-reload build in a browser's Web Worker.

import { createHostPage } from "./host-page-hot-reload.mjs";
import { startWorker } from "./host-worker-start.mjs";

export const startHostWorker = app => startWorker(createHostPage, app);
