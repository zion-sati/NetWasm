// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:clocks for a generated host.

const nanosecondsPerMillisecond = 1_000_000;

export const monotonicNow = () => BigInt(Math.floor(performance.now() * nanosecondsPerMillisecond));

// `now` gives the time as Date.now() does, with a fraction where the host has one.
export const systemNow = (canonical, now) => result => {
  const milliseconds = now();
  const seconds = Math.floor(milliseconds / 1000);
  const address = canonical.toNumber(result);
  const view = canonical.view();
  view.setBigInt64(address, BigInt(seconds), true);
  view.setUint32(address + 8,
    Math.min(999_999_999, Math.floor((milliseconds - seconds * 1000) * nanosecondsPerMillisecond)), true);
};
