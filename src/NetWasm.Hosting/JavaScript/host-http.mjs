// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:http for a generated host whose program sends requests: what its calls share. The functions of its imports are in
// host-http-messages.mjs and host-http-send.mjs, and a program loads those it calls.

import { createFutures } from "./host-futures.mjs";
import { createStreams } from "./host-streams.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";

export const createHttp = (host, canonical, { subtasks, waitables }, fetch = (...request) => globalThis.fetch(...request)) => Object.freeze({
  canonical,
  fetch,
  fail: host.fail,
  futures: createFutures(host, waitables),
  // The fields, requests and responses the program holds, by number.
  resources: createInteropHandleTable(),
  streams: createStreams(host, canonical, waitables),
  subtasks,
});
