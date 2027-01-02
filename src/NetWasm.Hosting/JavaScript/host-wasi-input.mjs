// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:cli/stdin for a generated host, which has no input: the program reads its end at once.

const dropped = 1;
const completed = 0;
const ok = 0;

export const createEmptyInput = canonical => ({
  // One stream and one future, which the program only passes back.
  open(result) {
    const address = canonical.toNumber(result);
    canonical.view().setInt32(address, 1, true);
    canonical.view().setInt32(address + 4, 2, true);
  },
  read: () => dropped,
  readResult(_future, result) {
    canonical.view().setUint8(canonical.toNumber(result), ok);
    return completed;
  },
  drop() {},
});
