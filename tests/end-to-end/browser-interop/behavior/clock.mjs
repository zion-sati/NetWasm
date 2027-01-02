// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The app's own wasi:clocks/system-clock, bundled into the generated host. A case replaces `now`.
const realTime = () => {
  const milliseconds = Date.now();
  return { seconds: BigInt(Math.floor(milliseconds / 1000)), nanoseconds: milliseconds % 1000 * 1_000_000 };
};

export const now = () => (globalThis.behaviorState?.now ?? realTime)();
export const getResolution = () => 1_000_000n;
