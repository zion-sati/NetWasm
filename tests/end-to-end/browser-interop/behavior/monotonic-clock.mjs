// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The app's own wasi:clocks/monotonic-clock, whose timers C# waits for.

// The longest timer JavaScript has.
const longest = 2 ** 31 - 1;

export const now = () => BigInt(Math.floor(performance.now() * 1_000_000));
export const getResolution = () => 1_000n;
export const waitFor = nanoseconds =>
  new Promise(resolve => setTimeout(resolve, Math.min(longest, Math.ceil(Number(nanoseconds) / 1_000_000))));
