// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:cli/stdout and stderr for a generated host. The host takes what the program writes at once, so no write of the
// program's waits.

import { createOutputQueue } from "./host-output.mjs";

const completed = 0;
const dropped = 1;
const ok = 0;
const failed = 1;
// The error-code cases of wasi:cli/types: io, illegal-byte-sequence, pipe.
const io = 0;

// `write` receives each write's bytes, as createOutputQueue gives them.
export function createProgramOutput(canonical, write) {
  const queue = createOutputQueue(write);
  return {
    // One stream and one future: their two ends each, which the program only passes back.
    open: () => (2n << 32n) | 1n,
    start: () => 3,
    write(_stream, address, length) {
      if (queue.readerGone) return dropped;
      const count = canonical.toNumber(length);
      queue.add(canonical.bytes(canonical.toNumber(address), count).slice());
      return (count << 4) | completed;
    },
    readResult(_future, result) {
      const address = canonical.toNumber(result);
      const view = canonical.view();
      view.setUint8(address, queue.readerGone ? failed : ok);
      if (queue.readerGone) view.setUint8(address + 1, io);
      return completed;
    },
    drop() {},
  };
}
