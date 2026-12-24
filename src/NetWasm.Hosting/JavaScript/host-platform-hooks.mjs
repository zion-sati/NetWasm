// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The clock and the random source of a generated host: the page's own functions, or the host's.

export function selectClock(now) {
  if (now === undefined) return () => performance.timeOrigin + performance.now();
  return () => {
    const milliseconds = now();
    if (typeof milliseconds !== "number" || !Number.isFinite(milliseconds) || milliseconds < 0) {
      throw new TypeError("page session now() must return non-negative epoch milliseconds");
    }
    return milliseconds;
  };
}

// Fills an integer array and returns it, as crypto.getRandomValues does. A page's function gets its bytes.
export function selectRandom(random) {
  if (random === undefined) return values => crypto.getRandomValues(values);
  return values => {
    random(new Uint8Array(values.buffer, values.byteOffset, values.byteLength));
    return values;
  };
}
