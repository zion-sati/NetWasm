// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The Component Model's functions for waiting, in a generated host whose program imports nothing that waits. Every call it
// makes completes at once, so it calls none of them.

import { NetWasmHostError } from "./managed-errors.mjs";

export function unexpectedWait() {
  throw new NetWasmHostError("The program waits for an operation that this host completes at once");
}
