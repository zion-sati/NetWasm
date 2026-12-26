// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { createProgramFiles } from "./host-wasi-files.mjs";

const contents = Uint8Array.from({ length: 10 }, (_, index) => index + 1);

function program(bits, files = new Map([["App.wasm.type-symbols", contents]])) {
  const memory = programMemory(bits);
  const { canonical, core } = memory;
  const served = createProgramFiles(canonical, files);
  const size = bits / 8;
  return {
    ...memory,
    files: served,
    // Opens a path as the program does; the result's tag and payload.
    open(path, directory = 1) {
      canonical.view().setInt32(0, directory, true);
      canonical.writeString(8, path);
      assert.equal(served.openAt(core(0), core(256)), 2);
      const view = canonical.view();
      return view.getUint8(256) === 0 ? { file: view.getInt32(256 + size, true) } : { error: view.getUint8(256 + size) };
    },
    startRead(file, offset) {
      served.read(file, offset, core(256));
      return canonical.view().getInt32(256, true);
    },
  };
}

test("the one directory has the files beside the program", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, files, pair, string } = program(bits);
    files.getDirectories(core(0));
    const [list, count] = pair(0);
    assert.equal(count, 1);
    assert.equal(canonical.view().getInt32(list, true), 1);
    assert.equal(string(list + bits / 8), "/netwasm-sidecars");
  }
});

test("a program without files has no directory", () => {
  const { core, files, pair } = program(32, new Map());
  files.getDirectories(core(0));
  assert.deepEqual(pair(0), [0, 0]);
});

test("a file is read in pieces, from where the program asks, to its end", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, files, open, startRead } = program(bits);
    const { file } = open("App.wasm.type-symbols");
    const stream = startRead(file, 3n);
    const read = length => {
      const status = files.readStream(stream, core(512), core(length));
      return { state: status & 0xf, bytes: [...canonical.bytes(512, status >> 4)] };
    };
    assert.deepEqual(read(4), { state: 0, bytes: [4, 5, 6, 7] });
    assert.deepEqual(read(0), { state: 0, bytes: [] });
    assert.deepEqual(read(100), { state: 0, bytes: [8, 9, 10] });
    assert.deepEqual(read(1), { state: 1, bytes: [] });
    canonical.bytes(256, 1).fill(9);
    assert.equal(files.readResult(1, core(256)), 0);
    assert.equal(canonical.bytes(256, 1)[0], 0);
    files.dropStream(stream);
    files.dropResult(1);
    assert.equal(startRead(file, 0n), stream, "a finished read's number is used again");
    assert.equal(open("App.wasm.type-symbols").file, stream + 1);
    // The file opened later is still in use, so the read's number is not the last.
    files.dropStream(stream);
    assert.equal(startRead(file, 0n), stream + 2);
  }
});

test("another path or directory is an error the program reads", () => {
  for (const bits of pointerSizes) {
    const { open } = program(bits);
    assert.deepEqual(open("App.wasm.tz-info"), { error: 19 });
    assert.deepEqual(open("App.wasm.type-symbols", 5), { error: 2 });
  }
});
