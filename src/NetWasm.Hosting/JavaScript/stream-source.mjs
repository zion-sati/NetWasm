// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A host source is an array or other iterable (read synchronously), an async iterable,
// or a WHATWG ReadableStream.
export function readSource(source) {
  if (source !== null && typeof source === "object" && typeof source.getReader === "function") {
    const reader = source.getReader();
    return { next: () => reader.read(), return: () => reader.cancel().catch(() => {}) };
  }
  // A source with both iterators is a synchronous provider's: the raw host pulls it at once.
  if (source !== null && typeof source === "object" && typeof source[Symbol.iterator] === "function") {
    const iterator = source[Symbol.iterator]();
    return { sync: true, next: () => iterator.next(), return: () => iterator.return?.() };
  }
  if (source !== null && typeof source === "object" && typeof source[Symbol.asyncIterator] === "function") {
    return source[Symbol.asyncIterator]();
  }
  throw new TypeError("a stream's source must be an iterable, an async iterable or a ReadableStream");
}
