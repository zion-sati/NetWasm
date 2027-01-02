// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a program that can wait needs of a generated host. A program that cannot loads none of it.

import { createSubtasks } from "./host-subtasks.mjs";
import { createWaitables } from "./host-waitables.mjs";

export function createWaits(host, canonical) {
  const waitables = createWaitables(canonical);
  const subtasks = createSubtasks(waitables);
  // The session's event loop takes the events.
  host.waits = waitables;
  host.closing.push(waitables.close);
  return Object.freeze({ waitables, subtasks });
}
