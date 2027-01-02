// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The app's own standard input. C# cannot wait for input in JavaScript, so it reads only a stream that has its bytes at once.

import { readByteChunk } from "./byte-chunk.mjs";
import { check, list, outcome } from "./host-served-checks.mjs";

const completed = 0;
const dropped = 1;
const ok = 0;
const failed = 1;
const blocked = -1;
const errorCodes = ["io", "illegal-byte-sequence", "pipe"];
const errorNames = "an error of io, illegal-byte-sequence or pipe";

export function createServedInput(canonical, waitables) {
  // What a read without bytes leaves the program to wait with. Nothing arrives for it, so the wait ends at once.
  const waiting = { abandon() {} };
  const handle = waitables.add(waiting);
  let chunks;
  let ending;
  let rest = new Uint8Array(0);
  return {
    canonical,
    handle,
    start([stream, future]) {
      chunks = stream[Symbol.iterator]?.();
      ending = future;
    },
    read(_stream, address, length) {
      if (chunks === undefined) return blocked;
      while (rest.length === 0) {
        const { done, value } = chunks.next();
        if (done) return dropped;
        rest = readByteChunk(value);
      }
      const taken = rest.subarray(0, canonical.toNumber(length));
      canonical.bytes(canonical.toNumber(address), taken.length).set(taken);
      rest = rest.subarray(taken.length);
      return (taken.length << 4) | completed;
    },
    readResult(_future, result) {
      const address = canonical.toNumber(result);
      // A promise cannot be waited for either: the input then ended well.
      const { tag, val } = typeof ending?.then === "function" ? { tag: "ok" } : outcome(ending);
      canonical.view().setUint8(address, tag === "ok" ? ok : failed);
      if (tag === "err") canonical.view().setUint8(address + 1, errorCodes.indexOf(check(errorCodes.includes(val), val, errorNames)));
      return completed;
    },
    end() {
      chunks?.return?.();
      waitables.remove(waiting);
    },
    drop() {},
  };
}

export const serveInput = ({ canonical, handle, start }, call) => result => {
  start(list(call()));
  const address = canonical.toNumber(result);
  canonical.view().setInt32(address, handle, true);
  canonical.view().setInt32(address + 4, handle, true);
};
