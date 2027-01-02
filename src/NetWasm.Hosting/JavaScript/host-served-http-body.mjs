// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The body of a response from the app's own client. The app's code runs apart from C#'s read, so it may call C#.

import { readByteChunk } from "./byte-chunk.mjs";
import { servedFailure } from "./host-served-functions.mjs";
import { readSource } from "./stream-source.mjs";

// `name` is the function's that gave the body, for messages.
export function readServedBody(name, body) {
  const source = readSource(body);
  const ask = call => Promise.resolve().then(call).catch(cause => { throw servedFailure(name, cause); });
  return {
    next: () => ask(async () => {
      const { done, value } = await source.next();
      return done ? { done } : { done, value: readByteChunk(value) };
    }),
    return: () => ask(() => source.return?.()),
  };
}
