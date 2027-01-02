// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Gives the program what the app's own WASI functions return, in the JavaScript shapes that the Component Model's
// JavaScript bindings use. `call` is the app's function.

import { check, list, u64 } from "./host-served-checks.mjs";

export const serveU64 = (_canonical, call) => () => u64(call());

export const serveInstant = (canonical, call) => result => {
  const instant = call();
  const { seconds, nanoseconds } = instant ?? {};
  check(typeof seconds === "bigint" && BigInt.asIntN(64, seconds) === seconds
    && Number.isInteger(nanoseconds) && nanoseconds >= 0 && nanoseconds < 1_000_000_000,
  instant, "{ seconds, nanoseconds } with a bigint and a number below 1,000,000,000");
  const address = canonical.toNumber(result);
  const view = canonical.view();
  view.setBigInt64(address, seconds, true);
  view.setUint32(address + 8, nanoseconds, true);
};

// As WASI says, fewer bytes than asked for are enough, but none are not.
export const serveBytes = (canonical, call) => (length, result) => {
  const most = BigInt.asUintN(64, length);
  const bytes = call(most);
  check(bytes instanceof Uint8Array && bytes.length <= most && (bytes.length > 0 || most === 0n),
    bytes, `a Uint8Array of 1 to ${most} bytes`);
  canonical.writeBytes(canonical.toNumber(result), bytes);
};

export const serveSeed = (canonical, call) => result => {
  const seed = list(call()).map(u64);
  check(seed.length === 2, seed, "two bigints");
  const address = canonical.toNumber(result);
  const view = canonical.view();
  seed.forEach((half, index) => view.setBigUint64(address + index * 8, half, true));
};
