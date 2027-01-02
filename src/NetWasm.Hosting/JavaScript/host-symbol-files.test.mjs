// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { readSymbols } from "./host-symbol-files.mjs";

const typeNames = Uint8Array.of(1, 2, 3);
const stackTraceNames = Uint8Array.of(4, 5);
const open = symbolFiles => {
  const host = { memory: new WebAssembly.Memory({ initial: 1 }), symbolFiles };
  return { host, read: readSymbols(host), at: (start, length) => [...new Uint8Array(host.memory.buffer, start, length)] };
};

test("the program learns a file's length, then gets the file", () => {
  const { read, at } = open({ typeNames, stackTraceNames });
  assert.equal(read(1, 0), 3);
  assert.deepEqual(at(0, 4), [0, 0, 0, 0]);
  assert.equal(read(1, 16), 3);
  assert.deepEqual(at(15, 5), [0, 1, 2, 3, 0]);
  assert.equal(read(2, 32), 2);
  assert.deepEqual(at(32, 3), [4, 5, 0]);
});

test("a program that takes edits gets the file its host has read", () => {
  const { read, at } = open({ typeNames: Object.freeze({ bytes: typeNames, types: new Map() }) });
  assert.equal(read(1, 0), 3);
  assert.equal(read(1, 16), 3);
  assert.deepEqual(at(16, 4), [1, 2, 3, 0]);
});

test("a 64-bit program's address is a BigInt", () => {
  const { read, at } = open({ typeNames });
  assert.equal(read(1, 0n), 3);
  assert.equal(read(1, 24n), 3);
  assert.deepEqual(at(24, 3), [1, 2, 3]);
});

test("a file the host does not have is no file, and an empty one is empty", () => {
  const { read } = open({ typeNames: new Uint8Array() });
  assert.equal(read(1, 0), 0);
  assert.equal(read(2, 0), -1);
  assert.equal(open({}).read(1, 0), -1);
});

test("the file goes to the memory the program has now", () => {
  const { host, read, at } = open({ typeNames });
  host.memory.grow(1);
  assert.equal(read(1, 65536), 3);
  assert.deepEqual(at(65536, 3), [1, 2, 3]);
});

test("an address above 2 GiB comes as a negative number", () => {
  let start;
  const buffer = new Proxy({}, { get() { throw new Error("read"); } });
  const native = globalThis.Uint8Array;
  globalThis.Uint8Array = class { constructor(_, address) { start = address; } set() {} };
  try {
    assert.equal(readSymbols({ memory: { buffer }, symbolFiles: { typeNames } })(1, -16), 3);
  } finally {
    globalThis.Uint8Array = native;
  }
  assert.equal(start, 4294967280);
});
