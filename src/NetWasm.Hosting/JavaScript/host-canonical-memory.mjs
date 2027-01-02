// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A generated host's side of the canonical ABI: addresses the program passes, and values the host allocates in the
// program's memory for it to free. The generator names the one for the program's pointer size.

const text = new TextEncoder();

export const createCanonicalMemory32 = host => canonicalMemory(host, {
  pointerSize: 4,
  reallocator: "cm32p2_realloc",
  // An i32 arrives signed.
  toNumber: value => value >>> 0,
  toCore: value => value,
  read: (view, address) => view.getUint32(address, true),
  write: (view, address, value) => view.setUint32(address, value, true),
});

export const createCanonicalMemory64 = host => canonicalMemory(host, {
  pointerSize: 8,
  reallocator: "cm64p2_realloc",
  toNumber: Number,
  toCore: BigInt,
  read: (view, address) => Number(view.getBigUint64(address, true)),
  write: (view, address, value) => view.setBigUint64(address, BigInt(value), true),
});

function canonicalMemory(host, { pointerSize, reallocator, toNumber, toCore, read, write }) {
  // Memory that grew has another buffer, so no view outlives a call into the program.
  const view = () => new DataView(host.memory.buffer);
  const allocate = (alignment, size) =>
    toNumber(host.exports[reallocator](toCore(0), toCore(0), toCore(alignment), toCore(size)));
  const canonical = {
    pointerSize,
    toNumber,
    view,
    bytes: (address, length) => new Uint8Array(host.memory.buffer, address, length),
    readPointer: address => read(view(), address),
    // Lists and strings: an address and a length. An empty one has no memory to free.
    writeBytes(address, bytes) {
      const contents = bytes.length === 0 ? 0 : allocate(1, bytes.length);
      if (bytes.length !== 0) canonical.bytes(contents, bytes.length).set(bytes);
      canonical.writePair(address, contents, bytes.length);
    },
    writeString: (address, value) => canonical.writeBytes(address, text.encode(value)),
    writeList(address, items, itemSize, writeItem) {
      const contents = items.length === 0 ? 0 : allocate(pointerSize, items.length * itemSize);
      items.forEach((item, index) => writeItem(contents + index * itemSize, item));
      canonical.writePair(address, contents, items.length);
    },
    writePair(address, first, second) {
      const target = view();
      write(target, address, first);
      write(target, address + pointerSize, second);
    },
  };
  return canonical;
}
