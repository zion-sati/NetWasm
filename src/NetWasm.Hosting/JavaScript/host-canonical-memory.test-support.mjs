// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A program's memory for the generated host's WASI tests, with an allocator that records what the host asked for.
import { createCanonicalMemory32, createCanonicalMemory64 } from "./host-canonical-memory.mjs";

export const pointerSizes = [32, 64];

export function programMemory(bits) {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const wide = bits === 64;
  const core = value => wide ? BigInt(value) : value;
  const allocations = [];
  let next = 4096;
  const host = {
    memory,
    exports: {
      [`cm${bits}p2_realloc`](address, size, alignment, length) {
        if (address !== core(0) || size !== core(0)) throw new Error("the host only allocates");
        next = Math.ceil(next / Number(alignment)) * Number(alignment);
        const allocated = next;
        next += Number(length);
        allocations.push([Number(alignment), Number(length)]);
        // Growing gives the memory another buffer, as an allocation may.
        memory.grow(1);
        return core(allocated);
      },
    },
  };
  const canonical = (wide ? createCanonicalMemory64 : createCanonicalMemory32)(host);
  const pair = address => [canonical.readPointer(address), canonical.readPointer(address + canonical.pointerSize)];
  return {
    allocations,
    canonical,
    core,
    pair,
    string(address) {
      const [contents, length] = pair(address);
      return new TextDecoder().decode(canonical.bytes(contents, length));
    },
  };
}
