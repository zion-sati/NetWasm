// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { writeOutput } from "./host-output.mjs";

const text = bytes => new TextDecoder().decode(bytes);

function open(sinks = {}) {
  const seen = [];
  const host = {
    memory: new WebAssembly.Memory({ initial: 1 }),
    wasi: { stdout: bytes => seen.push(`out ${text(bytes)}`), stderr: bytes => seen.push(`err ${text(bytes)}`), ...sinks },
  };
  const put = (address, value) => new Uint8Array(host.memory.buffer).set(new TextEncoder().encode(value), address);
  return { host, put, seen, write: writeOutput(host) };
}

test("each stream gets its bytes once the program has returned, in the order of the writes", async () => {
  const { put, seen, write } = open();
  put(16, "hello");
  write(1, 16, 5);
  // The program may use its bytes again as soon as the write returns.
  put(16, "again");
  write(2, 16, 5);
  write(1, 16, 2);
  assert.deepEqual(seen, []);
  await null;
  assert.deepEqual(seen, ["out hello", "err again", "out ag"]);
});

test("a 64-bit program's address is a BigInt, and memory may have grown", async () => {
  const { host, put, seen, write } = open();
  host.memory.grow(1);
  put(65540, "far");
  write(1, 65540n, 3);
  await null;
  assert.deepEqual(seen, ["out far"]);
});

test("an address above 2 GiB comes as a negative number", () => {
  const { host } = open();
  const native = globalThis.Uint8Array;
  let asked;
  globalThis.Uint8Array = class { constructor(_, address, length) { asked = [address, length]; } slice() { return this; } };
  try {
    writeOutput(host)(1, -16, 8);
  } finally {
    globalThis.Uint8Array = native;
  }
  assert.deepEqual(asked, [4294967280, 8]);
});

test("a write reads nothing outside the program's memory", async () => {
  const { seen, write } = open();
  assert.throws(() => write(1, 65536, 1), RangeError);
  assert.throws(() => write(1, 65530, 10), RangeError);
  assert.throws(() => write(1, 0, -1), RangeError);
  assert.throws(() => write(1, 2n ** 60n, 1), RangeError);
  await null;
  assert.deepEqual(seen, []);
});

test("a reader that failed gets nothing more, and the other stream goes on", async () => {
  let calls = 0;
  const { put, seen, write } = open({ stdout: () => { calls++; throw new Error("the page's own"); } });
  put(0, "x");
  write(1, 0, 1);
  write(1, 0, 1);
  write(2, 0, 1);
  await null;
  write(1, 0, 1);
  await null;
  assert.equal(calls, 1);
  assert.deepEqual(seen, ["err x"]);
});
