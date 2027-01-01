// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The collections that a host asks a program for when it is idle or quiet, on the timers of the page, worker or Node.js it runs
// in. Only a program whose collector collects has them, and only its generated module imports this.

import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { createSessionCollection } from "./session-collection.mjs";

export const createHostCollection = session => createSessionCollection({
  collectWhenIdle: session.collectWhenIdle,
  collectWhenQuiet: session.collectWhenQuiet,
  ended: session.failure,
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});
