// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The app's own standard output or error. Its writeViaStream gets everything C# writes as one stream of chunks, and answers
// when that has ended. C# never waits for it: a write is done once the chunk is in the stream.

import { createByteChannel } from "./host-byte-channel.mjs";
import { outcome } from "./host-served-checks.mjs";
import { servedFailure } from "./host-served-functions.mjs";

const completed = 0;
const dropped = 1;
const ok = 0;
const failed = 1;
const io = 0;

export function createServedOutput(host, canonical) {
  const { source, write, end } = createByteChannel();
  let result = ok;
  host.closing.push(end);
  return {
    host,
    source,
    fail() {
      result = failed;
      source.return();
    },
    // One stream and one future: their two ends each, which the program only passes back.
    open: () => (2n << 32n) | 1n,
    write(_stream, address, length) {
      const count = canonical.toNumber(length);
      return write(canonical.bytes(canonical.toNumber(address), count).slice()) ? (count << 4) | completed : dropped;
    },
    end,
    readResult(_future, target) {
      const address = canonical.toNumber(target);
      canonical.view().setUint8(address, result);
      canonical.view().setUint8(address + 1, io);
      return completed;
    },
    drop() {},
  };
}

export const serveOutput = ({ host, source, fail }, call) => () => {
  const name = host.serving;
  Promise.resolve(call(source)).then(answer => {
    if (outcome(answer).tag === "err") fail();
  }).catch(cause => host.fail(servedFailure(name, cause)));
  return 3;
};
