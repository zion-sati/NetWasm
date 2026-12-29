// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a program writes to standard output and standard error, in a generated host. The host takes each write at once.

const standardOutput = 1;

// `write` receives each write's bytes, in order. It is called once the program has returned to JavaScript: the runtime
// writes in the middle of ending a program too, where nothing may call into it. One that throws is a reader that has gone.
export function createOutputQueue(write) {
  const queue = {
    readerGone: false,
    add(bytes) {
      queueMicrotask(() => {
        if (queue.readerGone) return;
        try { write(bytes); } catch { queue.readerGone = true; }
      });
    },
  };
  return queue;
}

// The service for a program whose output the app does not serve. Only the generated module of a program that writes any
// imports it.
export function writeOutput(host) {
  const stdout = createOutputQueue(host.wasi.stdout);
  const stderr = createOutputQueue(host.wasi.stderr);
  return (stream, address, length) => {
    const queue = stream === standardOutput ? stdout : stderr;
    if (queue.readerGone) return;
    // A 32-bit address comes signed, a 64-bit one as a BigInt. The program may use its bytes again once this returns.
    const start = typeof address === "bigint" ? Number(address) : address >>> 0;
    queue.add(new Uint8Array(host.memory.buffer, start, length).slice());
  };
}
