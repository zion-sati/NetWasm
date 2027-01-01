// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The event loop of a program whose exports JavaScript calls. Only a program that can schedule work exports one, and only its
// generated module imports this.

import { createEventLoop } from "./host-event-loop.mjs";
import { createHostTurn } from "./host-turn.mjs";

export const createProgramEvents = ({ functions, waits, onFailure }) => createEventLoop({
  run: functions["netwasm.events.run"],
  resume: functions["netwasm.events.callback"],
  createTurn: createHostTurn,
  waits,
  onFailure,
});
