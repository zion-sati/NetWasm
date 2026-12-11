// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An address, length or count a guest passes, as a number. The ABI makes them unsigned, but a
// wasm32 guest passes them as i32 values, which JavaScript reads as signed, so an address at
// 2 GiB or above arrives negative; a wasm64 guest passes them as i64 bigints, read as signed too.
// A value that is neither is no guest value: it becomes NaN, which every bounds check rejects.
export function guestUnsigned(value) {
  if (typeof value === "bigint") return Number(BigInt.asUintN(64, value));
  return Number.isInteger(value) && value >= -0x8000_0000 && value <= 0xffff_ffff ? value >>> 0 : Number.NaN;
}
