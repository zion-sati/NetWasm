// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError } from "./managed-errors.mjs";

// A long crossing as a Number must be one JavaScript represents exactly.
export function safeNumber(value) {
  const number = Number(value);
  if (!Number.isSafeInteger(number)) throw new NetWasmHostError("i52 value is outside 2^53 - 1");
  return number;
}
