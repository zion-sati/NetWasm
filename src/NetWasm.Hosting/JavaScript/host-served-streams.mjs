// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Streams and results the app gives the program. What is there is read at once; what comes later, the program waits for.

import { servedFailure } from "./host-served-functions.mjs";
import { readSource } from "./stream-source.mjs";

const streamRead = 2;
const futureRead = 4;
const completed = 0;
const dropped = 1;
const cancelled = 2;
const blocked = -1;

export function createServedStreams(host, canonical, waitables) {
  const open = new Set();
  const end = async stream => {
    open.delete(stream);
    try { await stream.source.return?.(); } catch (cause) { host.fail(servedFailure(stream.name, cause)); }
  };
  host.closing.push(() => open.forEach(end));

  const accept = (stream, { done, value }) => {
    if (done) stream.ended = true;
    else stream.item = stream.items.read(value);
  };
  const wants = stream => stream.item === undefined && !stream.ended;
  // What a read gets of what is there, or undefined for nothing yet.
  const copy = (stream, { address, length }) => {
    if (stream.item === undefined) return stream.ended ? dropped : undefined;
    const { count, rest } = stream.items.write(canonical, address, length, stream.item);
    stream.item = rest;
    return count << 4 | completed;
  };
  const pull = async stream => {
    stream.pulling = true;
    while (stream.pending !== undefined && wants(stream)) accept(stream, await stream.source.next());
    stream.pulling = false;
    if (stream.pending === undefined) return;
    const outcome = copy(stream, stream.pending);
    stream.pending = undefined;
    waitables.raise(stream, streamRead, outcome);
  };

  // Ends an operation of the program's, which keeps what it had already got.
  const cancel = handle => {
    const waitable = waitables.find(handle);
    waitable.abandon();
    return waitables.recall(waitable) ?? cancelled;
  };

  return Object.freeze({
    // The program's end of a stream of the app's, by number. `items.read` takes what the source yields, or gives undefined
    // for nothing in it, and `items.write` copies it into the program's memory. `name` is for messages.
    give(name, source, items) {
      const stream = { name, items, source: readSource(source), item: undefined, ended: false, pending: undefined, pulling: false };
      stream.abandon = () => { stream.pending = undefined; };
      open.add(stream);
      return waitables.add(stream);
    },
    read(handle, address, length) {
      const stream = waitables.find(handle);
      const target = { address: canonical.toNumber(address), length: canonical.toNumber(length) };
      if (stream.source.sync) while (wants(stream)) accept(stream, stream.source.next());
      const outcome = copy(stream, target);
      if (outcome !== undefined) return outcome;
      stream.pending = target;
      if (!stream.pulling) pull(stream).catch(cause => host.fail(servedFailure(stream.name, cause)));
      return blocked;
    },
    cancelRead: cancel,
    endRead(handle) {
      const stream = waitables.find(handle);
      stream.abandon();
      waitables.remove(stream);
      end(stream);
    },
    // The program's end of a result, by number. `settle` gives it the app's answer, the result or a promise of it, which
    // `check` checks. `caught` makes the result of a promise that was rejected.
    openResult(name, check, caught) {
      const result = { value: undefined, pending: undefined };
      result.abandon = () => { result.pending = undefined; };
      return {
        handle: waitables.add(result),
        settle(answer) {
          if (typeof answer?.then !== "function") {
            result.value = check(answer);
            return;
          }
          answer.then(check, caught).then(value => {
            result.value = value;
            if (result.pending === undefined) return;
            result.pending(result.value);
            result.pending = undefined;
            waitables.raise(result, futureRead, completed);
          }).catch(cause => host.fail(servedFailure(name, cause)));
        },
      };
    },
    // `write` puts the result into the program's memory.
    readResult(handle, write) {
      const result = waitables.find(handle);
      if (result.value === undefined) {
        result.pending = write;
        return blocked;
      }
      write(result.value);
      return completed;
    },
    cancelResult: cancel,
    endResult(handle) {
      const result = waitables.find(handle);
      result.abandon();
      waitables.remove(result);
    },
  });
}
