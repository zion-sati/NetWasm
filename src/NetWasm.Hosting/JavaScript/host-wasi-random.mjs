// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:random for a generated host. `fill` fills an array with random bytes, as crypto.getRandomValues does.

// The most bytes crypto.getRandomValues fills at once.
const chunkSize = 65536;
const largest = 0x7fffffff;

export const getRandomBytes = (canonical, fill) => (length, result) => {
  const count = Number(BigInt.asUintN(64, length));
  if (count > largest) throw new RangeError("random byte request is too large");
  const bytes = new Uint8Array(count);
  for (let offset = 0; offset < count; offset += chunkSize) fill(bytes.subarray(offset, offset + chunkSize));
  canonical.writeBytes(canonical.toNumber(result), bytes);
};

export const getRandomU64 = fill => () => fill(new BigInt64Array(1))[0];
