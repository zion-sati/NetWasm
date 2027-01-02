// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A stream of bytes that the program writes and the host reads, in a generated host. A write never waits: the host keeps
// what it has not read yet.
export function createByteChannel() {
  let chunks = [];
  // Taking a chunk moves an index, since shifting the array takes time for every chunk behind it.
  let first = 0;
  let ended = false;
  let abandoned = false;
  // What a read that found nothing waits with.
  let arrived = () => {};

  const take = () => {
    const value = chunks[first++];
    if (first === chunks.length) {
      chunks = [];
      first = 0;
    }
    return { done: false, value };
  };

  return Object.freeze({
    // Whether the host still reads.
    write(bytes) {
      if (abandoned) return false;
      chunks.push(bytes);
      arrived();
      return true;
    },
    end() {
      ended = true;
      arrived();
    },
    source: Object.freeze({
      async next() {
        while (chunks.length === 0 && !ended) await new Promise(resolve => { arrived = resolve; });
        return chunks.length === 0 ? { done: true, value: undefined } : take();
      },
      async return() {
        abandoned = true;
        chunks = [];
        first = 0;
        return { done: true, value: undefined };
      },
      [Symbol.asyncIterator]() { return this; },
    }),
  });
}
