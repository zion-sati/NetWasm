// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { isContractError } from "./contract-error.mjs";

// An execution result keeps a stable code, a message and at most a one-line
// detail. A failure the host caught but did not expect (a trap with no managed
// exception, a host defect, a generated adapter breaking its contract) gives
// its whole stack, cause chain included, to the diagnostic stream here, so it
// can be diagnosed from the first run that shows it. A contract error is a
// deliberate rejection of the caller's input; its message is all it needs,
// and a failure with no caught value has nothing more to give.
export function reportUnexpectedFailure(code, cause) {
  if (cause === undefined || isContractError(cause)) return;
  console.error(`NetWasm ${code}:`, cause);
}
