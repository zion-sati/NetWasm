// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The Component Model's streams of bytes, in a generated host whose program can wait. The program writes one that the host
// reads, such as a request's body, or reads one that the host supplies later, such as a response's.

import { createByteChannel } from "./host-byte-channel.mjs";

const streamRead = 2;
const completed = 0;
const dropped = 1;
const cancelled = 2;
const blocked = -1;

export function createStreams(host, canonical, waitables) {
  const sources = new Set();
  const end = source => {
    sources.delete(source);
    source.return().catch(host.fail);
  };
  host.closing.push(() => sources.forEach(end));

  // What a read gets of what has arrived, or undefined for nothing yet. The rest of a long chunk waits for the next read.
  const copy = (reader, { address, length }) => {
    if (reader.chunk === undefined) return reader.ended ? dropped : undefined;
    const taken = reader.chunk.subarray(0, length);
    canonical.bytes(address, taken.length).set(taken);
    reader.chunk = taken.length === reader.chunk.length ? undefined : reader.chunk.subarray(taken.length);
    return taken.length << 4 | completed;
  };
  // Reads on until the program's read has something. One that ended meanwhile leaves what arrives to the next.
  const pull = async reader => {
    reader.pulling = true;
    while (reader.pending !== undefined && reader.chunk === undefined && !reader.ended) {
      const { done, value } = await reader.source.next();
      if (done) reader.ended = true;
      else if (value.length !== 0) reader.chunk = value;
    }
    reader.pulling = false;
    if (reader.pending === undefined) return;
    const outcome = copy(reader, reader.pending);
    reader.pending = undefined;
    waitables.raise(reader, streamRead, outcome);
  };

  // The program's end of a stream the host supplies, by number.
  const give = source => {
    sources.add(source);
    const reader = { source, chunk: undefined, ended: false, pending: undefined, pulling: false };
    reader.abandon = () => { reader.pending = undefined; };
    return waitables.add(reader);
  };

  return Object.freeze({
    give,
    // The host's end of a stream the program gave it.
    take(handle) {
      const reader = waitables.find(handle);
      waitables.remove(reader);
      sources.delete(reader.source);
      return reader.source;
    },
    // Both ends of a new stream: the one the program writes, then the one it gives the host.
    open() {
      const channel = createByteChannel();
      // A write never waits, so there is none to abandon.
      const writer = waitables.add({ channel, abandon() {} });
      return BigInt(writer) << 32n | BigInt(give(channel.source));
    },
    write(handle, address, length) {
      const count = canonical.toNumber(length);
      const bytes = canonical.bytes(canonical.toNumber(address), count).slice();
      return waitables.find(handle).channel.write(bytes) ? count << 4 | completed : dropped;
    },
    cancelWrite() {
      throw new WebAssembly.RuntimeError("no stream write is pending");
    },
    endWrite(handle) {
      const writer = waitables.find(handle);
      writer.channel.end();
      waitables.remove(writer);
    },
    read(handle, address, length) {
      const reader = waitables.find(handle);
      const target = { address: canonical.toNumber(address), length: canonical.toNumber(length) };
      const outcome = copy(reader, target);
      if (outcome !== undefined) return outcome;
      reader.pending = target;
      if (!reader.pulling) pull(reader).catch(host.fail);
      return blocked;
    },
    // Ends the program's read, which gives what had arrived for it. What arrives later is the next read's.
    cancelRead(handle) {
      const reader = waitables.find(handle);
      reader.abandon();
      return waitables.recall(reader) ?? cancelled;
    },
    endRead(handle) {
      const reader = waitables.find(handle);
      reader.abandon();
      waitables.remove(reader);
      end(reader.source);
    },
  });
}
