// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The Component Model's futures, in a generated host whose program can wait: a value that the program gives the host, or
// the host the program, once it is known.

const futureRead = 4;
const completed = 0;
const blocked = -1;

export function createFutures(host, waitables) {
  const nothing = () => {};

  // The program's end of a future of the host's, by number. `promise` must not reject for a reason the program expects.
  const give = promise => {
    const reader = { settled: false, value: undefined, pending: undefined };
    reader.abandon = () => { reader.pending = undefined; };
    promise.then(value => {
      reader.settled = true;
      reader.value = value;
      if (reader.pending === undefined) return;
      reader.pending(value);
      reader.pending = undefined;
      waitables.raise(reader, futureRead, completed);
    }).catch(host.fail);
    return waitables.add(Object.assign(reader, { promise }));
  };

  return Object.freeze({
    give,
    // The host's end of a future the program gave it: a promise.
    take(handle) {
      const reader = waitables.find(handle);
      waitables.remove(reader);
      return reader.promise;
    },
    // Both ends of a new future: the one the program writes, then the one it gives the host.
    open() {
      let settle;
      const promise = new Promise(resolve => { settle = resolve; });
      const writer = waitables.add({ settle, written: false, abandon: nothing });
      return BigInt(writer) << 32n | BigInt(give(promise));
    },
    write(handle, value) {
      const writer = waitables.find(handle);
      writer.written = true;
      writer.settle(value);
      return completed;
    },
    endWrite(handle) {
      const writer = waitables.find(handle);
      if (!writer.written) throw new WebAssembly.RuntimeError("a future was dropped before it was written");
      waitables.remove(writer);
    },
    // `lower` writes the value into the program's memory.
    read(handle, lower) {
      const reader = waitables.find(handle);
      if (!reader.settled) {
        reader.pending = lower;
        return blocked;
      }
      lower(reader.value);
      return completed;
    },
    endRead(handle) {
      const reader = waitables.find(handle);
      reader.abandon();
      waitables.remove(reader);
    },
  });
}
