// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createBrowserFileMounts } from "./browser-file-mounts.mjs";
import { pointerSizes } from "./host-canonical-memory.test-support.mjs";
import * as changes from "./host-wasi-file-changes.mjs";
import * as paths from "./host-wasi-file-paths.mjs";
import * as streams from "./host-wasi-file-streams.mjs";
import { buffer, create, errors, fileProgram, read, write } from "./host-wasi-files.test-support.mjs";
import { createFileSystem } from "./host-wasi-filesystem.mjs";

function program(bits, { files = new Map(), mounts = createBrowserFileMounts({ readBlobSync: null, openInPlace: null }) } = {}) {
  const app = fileProgram(bits, { ...paths, ...changes, ...streams },
    (host, canonical) => createFileSystem(host, canonical, { files, hostFiles: mounts.hostFiles }));
  return { ...app, mounts };
}

const onEachPointerSize = (name, run) => test(name, async () => {
  for (const bits of pointerSizes) await run(bits);
});

onEachPointerSize("a program writes a file and reads it back", bits => {
  const app = program(bits);
  const file = app.open("notes.txt", { flags: create, access: read | write });
  assert.equal(app.write(file, 0n, [1, 2, 3], [4, 5]), "ok");
  assert.equal(app.write(file, 4n, [6, 7]), "ok");
  assert.deepEqual(app.read(file, 0n, 2), { bytes: [1, 2, 3, 4, 6, 7], end: "ok" });
  assert.deepEqual(app.read(file, 5n), { bytes: [7], end: "ok" });
  assert.equal(app.sync(file), "ok");
  assert.equal(app.resize(file, 2n), "ok");
  assert.equal(app.stat(file).size, 2n);
  app.call.dropDescriptor(file);
  assert.throws(() => app.stat(file), /stale NetWasm handle/);
});

onEachPointerSize("a program changes and lists directories", bits => {
  const app = program(bits);
  assert.equal(app.change("createDirectoryAt", "work"), "ok");
  assert.deepEqual(app.change("createDirectoryAt", "work"), { error: errors.exist });
  assert.equal(typeof app.open("work/a", { flags: create, access: write }), "number");
  assert.equal(app.symlink("a", "work/link"), "ok");
  assert.equal(app.readlink("work/link"), "a");
  assert.deepEqual(app.readlink("work/none"), { error: errors.noEntry });
  assert.equal(app.change("createDirectoryAt", "work/sub"), "ok");
  assert.deepEqual(app.list(app.open("work", { flags: 2 })), { entries: [["a", 5], ["link", 4], ["sub", 2]], end: "ok" });
  assert.deepEqual(app.change("removeDirectoryAt", "work"), { error: errors.notEmpty });
  assert.equal(app.rename("work/a", "b"), "ok");
  assert.equal(app.change("unlinkFileAt", "b"), "ok");
  assert.equal(app.change("unlinkFileAt", "work/link"), "ok");
  assert.equal(app.change("removeDirectoryAt", "work/sub"), "ok");
  assert.equal(app.change("removeDirectoryAt", "work"), "ok");
  assert.deepEqual(app.list(app.root), { entries: [["tmp", 2]], end: "ok" });
});

onEachPointerSize("a file has its type, size and times", bits => {
  const app = program(bits);
  const file = app.open("a", { flags: create, access: read | write });
  app.write(file, 0n, [1, 2, 3]);
  assert.equal(app.symlink("a", "link"), "ok");
  assert.equal(app.setTimes("a", 10n, 20n), "ok");
  const { times, ...status } = app.statAt("a");
  assert.deepEqual(status, { type: 5, links: 1n, size: 3n });
  assert.deepEqual(times.slice(0, 2), [[10n, 500_000_000], [20n, 500_000_000]]);
  assert.equal(app.setTimes("a", undefined, 30n), "ok");
  assert.deepEqual(app.stat(file).times.slice(0, 2), [[10n, 500_000_000], [30n, 500_000_000]]);
  assert.equal(app.statAt("link", 0).type, 4);
  assert.equal(app.statAt("link", 1).type, 5);
  assert.deepEqual(app.statAt("none"), { error: errors.noEntry });
});

onEachPointerSize("the program's own files are beside the others, and read-only", bits => {
  const app = program(bits, { files: new Map([["App.type-names", Uint8Array.of(7, 8, 9)]]) });
  assert.deepEqual([...app.directories.keys()].sort(), ["/", "/netwasm-sidecars"]);
  const directory = app.directories.get("/netwasm-sidecars");
  const file = app.open("App.type-names", { directory });
  assert.deepEqual(app.read(file, 1n), { bytes: [8, 9], end: "ok" });
  assert.deepEqual(app.stat(file).times, [undefined, undefined, undefined]);
  assert.deepEqual(app.open("new", { directory, flags: create, access: write }), { error: errors.readOnly });
});

test("a name in memory may be one Windows keeps for itself, and no path leaves the root", () => {
  const app = program(32);
  for (const name of ["c:d", "con", "end."]) {
    assert.equal(typeof app.open(name, { flags: create, access: write }), "number");
    assert.equal(app.change("unlinkFileAt", name), "ok");
  }
  assert.deepEqual(app.open("a\\b", { flags: create, access: write }), { error: errors.io });
  for (const path of ["../a", "/a", "tmp/../../a"]) {
    assert.deepEqual(app.open(path, { flags: create, access: write }), { error: errors.notPermitted });
  }
});

test("a program sees what JavaScript mounts", async () => {
  const app = program(32);
  await app.mounts.mount("/input/notes.txt", new Blob(["hello"]));
  const file = app.open("input/notes.txt");
  assert.equal(String.fromCharCode(...app.read(file, 0n).bytes), "hello");
  assert.deepEqual(app.open("input/notes.txt", { access: write }), { error: errors.readOnly });
});

test("a failed read or write is told by its future", () => {
  const app = program(32);
  assert.equal(typeof app.open("a", { flags: create, access: write }), "number");
  assert.deepEqual(app.write(app.open("a"), 0n, [1]), { error: errors.badDescriptor });
  assert.deepEqual(app.list(app.open("a")), { entries: [], end: { error: 23 } });
});

test("the outcome of a write is not known before the write ends", () => {
  const app = program(32);
  const stream = Number(app.call.createWriteStream() & 0xffff_ffffn);
  const future = app.call.writeFile(app.open("a", { flags: create, access: write }), stream, 0n);
  assert.throws(() => app.readFuture(future), { name: "NetWasmHostError", message: /before it ended the write$/ });
});

test("no operation waits, so none is cancelled", () => {
  for (const cancel of ["cancelReadStream", "cancelOutcome"]) {
    assert.throws(() => streams[cancel]()(1), { message: "no file operation is pending" });
  }
});

test("a read the program leaves closes its file, and so does the end of the program", () => {
  const mounts = createBrowserFileMounts({ readBlobSync: null, openInPlace: null });
  const open = new Set();
  const hostFiles = {
    ...mounts.hostFiles,
    openSync(...given) {
      const handle = mounts.hostFiles.openSync(...given);
      open.add(handle);
      return handle;
    },
    closeSync(handle) {
      mounts.hostFiles.closeSync(handle);
      open.delete(handle);
    },
  };
  const app = program(32, { mounts: { ...mounts, hostFiles } });
  const file = app.open("a", { flags: create, access: read | write });
  app.write(file, 0n, [1, 2, 3]);
  const begin = () => {
    const { stream } = app.startRead(file);
    assert.equal(app.call.readFileStream(stream, buffer, 1), 1 << 4);
    return stream;
  };
  const left = begin();
  assert.equal(open.size, 1);
  app.call.dropReadStream(left);
  assert.equal(open.size, 0);
  begin();
  app.host.closing.forEach(close => close());
  assert.equal(open.size, 0);
});
