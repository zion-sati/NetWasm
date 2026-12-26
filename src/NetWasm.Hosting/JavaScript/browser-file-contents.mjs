// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Where the bytes of a file in the browser's file system are. Each kind has `size`, `read(target, position)`, which
// gives how many bytes it copied, and `slice`, all bytes. Those that can be written have `write` and `truncate` too.

export function memoryContents(data) {
  const resize = length => {
    const resized = new Uint8Array(length);
    resized.set(data.subarray(0, length));
    data = resized;
  };
  return {
    size: () => data.byteLength,
    slice: () => data.slice(),
    read(target, position) {
      const bytes = data.subarray(position, position + target.byteLength);
      target.set(bytes);
      return bytes.byteLength;
    },
    write(source, position) {
      if (position + source.byteLength > data.byteLength) resize(position + source.byteLength);
      data.set(source, position);
      return source.byteLength;
    },
    truncate: resize,
  };
}

// What the user picked, read where it is.
export function blobContents(blob, readBlobSync) {
  return {
    size: () => blob.size,
    read(target, position) {
      const start = Math.min(position, blob.size);
      const bytes = readBlobSync(blob, start, Math.min(start + target.byteLength, blob.size));
      target.set(bytes);
      return bytes.byteLength;
    },
  };
}
