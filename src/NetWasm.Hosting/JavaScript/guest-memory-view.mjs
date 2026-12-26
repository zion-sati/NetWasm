// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A view stays valid until memory grows and replaces its buffer. One cache, keyed by the buffer, serves every memory in
// the realm.
let viewedBuffer;
let cachedView;

export function bufferView(buffer) {
  if (buffer !== viewedBuffer) {
    viewedBuffer = buffer;
    cachedView = new DataView(buffer);
  }
  return cachedView;
}
