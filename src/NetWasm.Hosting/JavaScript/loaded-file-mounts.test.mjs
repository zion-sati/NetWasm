// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";

import { createBrowserFileMounts } from "./browser-file-mounts.mjs";
import { createLoadedFileMounts } from "./loaded-file-mounts.mjs";

const page = Object.freeze({ readBlobSync: null, openInPlace: null });
const importMounting = () => import("./netwasm.file-mounting.mjs");

function counted(load = importMounting) {
  const calls = { count: 0, attempts: [] };
  const mounts = createLoadedFileMounts(page, attempt => { calls.count++; calls.attempts.push(attempt); return load(); });
  return { calls, mounts };
}

function read(hostFiles, path) {
  const handle = hostFiles.openSync(path, "r");
  const bytes = new Uint8Array(hostFiles.statSync(path).size);
  hostFiles.readSync(handle, bytes, 0, bytes.byteLength, 0);
  hostFiles.closeSync(handle);
  return new TextDecoder().decode(bytes);
}

test("a program uses its files without the code that mounts", () => {
  const { calls, mounts } = counted();
  const { hostFiles } = mounts;
  const handle = hostFiles.openSync("/tmp/a.txt", "w");
  hostFiles.writeSync(handle, new TextEncoder().encode("own"), 0, 3, 0);
  hostFiles.closeSync(handle);
  assert.equal(read(hostFiles, "/tmp/a.txt"), "own");
  hostFiles.renameSync("/tmp/a.txt", "/tmp/b.txt");
  hostFiles.unlinkSync("/tmp/b.txt");
  assert.deepEqual(mounts.list(), []);
  assert.throws(() => mounts.unmount("/nothing"), { name: "TypeError", message: "'/nothing' is not mounted" });
  assert.equal(calls.count, 0);
});

test("mounts made together load the code once and are made in their order", async () => {
  const { calls, mounts } = counted();
  const first = mounts.mount("/input", new Blob(["one"]));
  const second = mounts.mount("/input", new Blob(["two"]));
  const third = mounts.mount("/other/file", new Blob(["three"]));
  await first;
  await assert.rejects(second, { name: "TypeError", message: /^'\/input' is already (mounted|in use)$/u });
  await third;
  assert.equal(calls.count, 1);
  assert.equal(read(mounts.hostFiles, "/input"), "one");
  assert.equal(read(mounts.hostFiles, "/other/file"), "three");
  assert.deepEqual(mounts.list().map(({ guestPath }) => guestPath), ["/input", "/other/file"]);

  mounts.unmount("/input");
  assert.throws(() => mounts.hostFiles.statSync("/input"), { code: "ENOENT" });
  await mounts.mount("/input", new Blob(["again"]));
  assert.equal(read(mounts.hostFiles, "/input"), "again");
  assert.equal(calls.count, 1);
});

test("a failed load fails its calls, and the next call loads again", async () => {
  const offline = new TypeError("Failed to fetch dynamically imported module");
  let online = false;
  const { calls, mounts } = counted(() => online ? importMounting() : Promise.reject(offline));
  const failed = await Promise.allSettled([mounts.mount("/a", new Blob(["a"])), mounts.sync("/a")]);
  assert.deepEqual(failed.map(({ reason }) => reason), [offline, offline]);
  assert.equal(calls.count, 1);
  assert.throws(() => mounts.hostFiles.statSync("/a"), { code: "ENOENT" });

  online = true;
  await mounts.mount("/a", new Blob(["a"]));
  assert.equal(read(mounts.hostFiles, "/a"), "a");
  // The host asks for another address each time, since a browser may keep a failed import.
  assert.deepEqual(calls.attempts, [0, 1]);
});

test("a file that is not the mounting code fails its call, and the next call loads again", async () => {
  const { calls, mounts } = counted(() => calls.count === 1 ? Promise.resolve({}) : importMounting());
  await assert.rejects(mounts.mount("/a", new Blob(["a"])), TypeError);
  await mounts.mount("/a", new Blob(["a"]));
  assert.equal(read(mounts.hostFiles, "/a"), "a");
  assert.deepEqual(calls.attempts, [0, 1]);
});

test("the end of a worker unlocks the files that the loaded code opened", async () => {
  const closed = [];
  const openInPlace = async ({ name }) => ({ lastModified: 0, size: () => 0, close: () => { closed.push(name); } });
  const mounts = createLoadedFileMounts({ readBlobSync: null, openInPlace }, importMounting);
  mounts.close();
  await mounts.mount("/a", { name: "a" }, { inPlace: true });
  await mounts.mount("/b", { name: "b" }, { inPlace: true });
  mounts.close();
  assert.deepEqual([mounts.list(), closed], [[], ["a", "b"]]);
});

test("what cannot be mounted is refused as by a host that has the code inside", async () => {
  const refusals = async mounts => {
    await mounts.mount("/taken", new Blob(["t"]));
    const calls = [
      () => mounts.mount("/a/../b", new Blob([])), () => mounts.mount("/a\\b", new Blob([])), () => mounts.mount(1, new Blob([])),
      () => mounts.mount("/", new Blob([])), () => mounts.mount("/taken", new Blob([])), () => mounts.mount("/taken/x", new Blob([])),
      () => mounts.mount("/c", null), () => mounts.mount("/c", {}), () => mounts.mount("/c", new Blob([]), { inplace: true }),
      () => mounts.mount("/c", new Blob([]), null), () => mounts.mount("/c", new Blob([]), { inPlace: true }),
      () => mounts.sync("/taken"), () => mounts.sync("/c"),
    ];
    const outcomes = [];
    for (const call of calls) outcomes.push(await call().then(() => "mounted", error => `${error.name}: ${error.message}`));
    return outcomes;
  };
  const outcomes = await refusals(createLoadedFileMounts(page, importMounting));
  assert.deepEqual(outcomes, await refusals(createBrowserFileMounts(page)));
  assert.equal(outcomes.includes("mounted"), false);
});

test("a worker's host reads a picked file, and uses a private one, where it is", async () => {
  const bytes = new TextEncoder().encode("picked");
  const log = [];
  const contents = { lastModified: 1, size: () => 0, flush: () => log.push("flush"), close: () => log.push("close") };
  const mounts = createLoadedFileMounts({
    readBlobSync: (_, start, end) => bytes.subarray(start, end),
    openInPlace: async (handle, guestPath) => { log.push(`open ${handle} ${guestPath}`); return contents; },
  }, importMounting);
  await mounts.mount("/picked", new Blob([bytes]));
  assert.equal(read(mounts.hostFiles, "/picked"), "picked");
  await mounts.mount("/private", "handle", { inPlace: true });
  await mounts.sync("/private");
  mounts.unmount("/private");
  assert.deepEqual(log, ["open handle /private", "flush", "close"]);
});

// The build publishes the file as it stands, so nothing beside it would answer an import.
test("the code that mounts is one file", async () => {
  const source = await readFile(new URL("./netwasm.file-mounting.mjs", import.meta.url), "utf8");
  assert.doesNotMatch(source, /^\s*import\b|\bimport\s*\(|\bfrom\s+"/mu);
  assert.deepEqual(Object.keys(await importMounting()), ["createFileMounting"]);
});
