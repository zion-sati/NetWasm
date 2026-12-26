// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createBrowserFileMounts } from "./browser-file-mounts.mjs";
import { pointerSizes } from "./host-canonical-memory.test-support.mjs";
import * as streams from "./host-served-file-streams.mjs";
import { createServedFiles } from "./host-served-files.mjs";
import * as paths from "./host-wasi-file-paths.mjs";
import { buffer, create, errors, fileProgram, read, returned, write } from "./host-wasi-files.test-support.mjs";
import { createWaits } from "./host-waits.mjs";
import { readSyncFuture, syncDrainKey } from "./sync-values.mjs";
import { createWasiFilesystem } from "./wasi-filesystem.mjs";

const disposal = Symbol.dispose ?? Symbol.for("dispose");
const ok = { tag: "ok" };
const failed = tag => Object.assign(new Error(tag), { payload: { tag } });
const turn = () => new Promise(resolve => { setImmediate(resolve); });

// An app's own files: it has the directories `getDirectories` returns.
function program(bits, getDirectories, files = new Map()) {
  let waits;
  const app = fileProgram(bits, { ...paths, ...streams }, (host, canonical) => {
    waits = createWaits(host, canonical);
    waits.waitables.observe(() => {});
    return createServedFiles(host, canonical, waits, getDirectories, files);
  });
  const { call, canonical, core } = app;
  return {
    ...app,
    waits,
    // What a call that was not done yet ends with: the event the program takes, which is none if it does not wait.
    async finish(waitable) {
      const set = waits.waitables.createSet();
      waits.waitables.join(waitable, set);
      await turn();
      const event = waits.waitables.take(set);
      waits.waitables.join(waitable, 0);
      return event;
    },
    statRoot: () => call.stat(app.root, core(512)),
    openAt: path => {
      canonical.view().setInt32(0, app.root, true);
      canonical.writeString(8, path);
      return call.openAt(core(0), core(512));
    },
  };
}

// A store with the shapes an app writes: the file system in memory, whose outcomes are values and thrown errors here.
function memoryStore() {
  const { hostFiles } = createBrowserFileMounts({ readBlobSync: null, openInPlace: null });
  const { preopens } = createWasiFilesystem(Object.freeze({
    hostFiles, preopens: Object.freeze([Object.freeze({ access: "readWrite", guestPath: "/", hostPath: "/" })]),
  }));
  const settle = ({ tag, val }) => {
    if (tag === "err") throw Object.assign(new Error(val.tag), { payload: val });
    return val instanceof Object && "readViaStream" in val ? new Descriptor(val) : val;
  };
  const atOnce = ([stream, ending]) => [[...stream], readSyncFuture(ending)()];
  const answers = ["createDirectoryAt", "readlinkAt", "removeDirectoryAt", "setSize", "setTimesAt", "stat", "statAt", "symlinkAt",
    "openAt", "sync", "unlinkFileAt"];
  class Descriptor {
    constructor(inner) {
      this.inner = inner;
      for (const name of answers) this[name] = (...given) => settle(inner[name](...given));
    }
    renameAt(from, directory, to) { return settle(this.inner.renameAt(from, directory.inner, to)); }
    readViaStream(offset) { return atOnce(this.inner.readViaStream(offset)); }
    readDirectory() { return atOnce(this.inner.readDirectory()); }
    writeViaStream(data, offset) {
      const chunks = data[Symbol.iterator]();
      return readSyncFuture(this.inner.writeViaStream({ [syncDrainKey]: () => chunks.next().value ?? null }, offset))();
    }
  }
  return () => preopens.getDirectories().map(([directory, path]) => [new Descriptor(directory), path]);
}

const onEachPointerSize = (name, run) => test(name, async () => {
  for (const bits of pointerSizes) await run(bits);
});

onEachPointerSize("C# that cannot wait uses the app's own files", bits => {
  const app = program(bits, memoryStore());
  const file = app.open("notes.txt", { flags: create, access: read | write });
  assert.equal(app.write(file, 0n, [1, 2, 3], [4, 5]), "ok");
  assert.deepEqual(app.read(file, 1n, 2), { bytes: [2, 3, 4, 5], end: "ok" });
  assert.equal(app.sync(file), "ok");
  assert.equal(app.resize(file, 2n), "ok");
  assert.equal(app.stat(file).size, 2n);
  assert.equal(app.setTimes("notes.txt", 10n, 20n), "ok");
  assert.deepEqual(app.statAt("notes.txt").times.slice(0, 2), [[10n, 500_000_000], [20n, 500_000_000]]);
  assert.equal(app.change("createDirectoryAt", "work"), "ok");
  assert.equal(app.rename("notes.txt", "work/a"), "ok");
  assert.equal(app.symlink("a", "work/link"), "ok");
  assert.equal(app.readlink("work/link"), "a");
  assert.deepEqual(app.list(app.open("work", { flags: 2 })), { entries: [["a", 5], ["link", 4]], end: "ok" });
  assert.equal(app.change("unlinkFileAt", "work/link"), "ok");
  app.call.dropDescriptor(file);
  assert.throws(() => app.call.dropDescriptor(file), /invalid descriptor/);
  assert.deepEqual(app.failures, []);
});

onEachPointerSize("a payload is the error C# gets", bits => {
  const app = program(bits, memoryStore());
  assert.deepEqual(app.open("none"), { error: errors.noEntry });
  assert.deepEqual(app.change("removeDirectoryAt", "none"), { error: errors.noEntry });
  assert.deepEqual(app.write(app.open("a", { flags: create }), 0n, [1]), { error: errors.badDescriptor });
  assert.deepEqual(app.list(app.open("a")), { entries: [], end: { error: 23 } });
  const thrower = program(bits, () => [[{
    readViaStream() { throw failed("access"); }, writeViaStream() { throw failed("read-only"); },
  }, "/"]]);
  assert.deepEqual(thrower.read(thrower.root, 0n), { bytes: [], end: { error: 0 } });
  assert.deepEqual(thrower.write(thrower.root, 0n, [1]), { error: errors.readOnly });
  assert.deepEqual([...app.failures, ...thrower.failures], []);
});

onEachPointerSize("the program's own files are beside the app's", bits => {
  const app = program(bits, () => [[{}, "/"]], new Map([["App.type-names", Uint8Array.of(7, 8, 9)]]));
  assert.deepEqual([...app.directories.keys()], ["/netwasm-sidecars", "/"]);
  const directory = app.directories.get("/netwasm-sidecars");
  assert.deepEqual(app.read(app.open("App.type-names", { directory }), 1n), { bytes: [8, 9], end: "ok" });
  assert.deepEqual(app.open("other", { directory }), { error: errors.noEntry });
  assert.deepEqual([...program(bits, () => []).directories], []);
});

onEachPointerSize("C# waits for a promise of the app's files", async bits => {
  const stat = { type: { tag: "directory" }, linkCount: 1n, size: 5n };
  const answers = [async () => stat, async () => { throw failed("no-entry"); }];
  const app = program(bits, () => [[{ stat: () => answers.shift()() }, "/"]]);
  const subtask = app.statRoot();
  assert.equal(subtask & 0xf, 1);
  assert.deepEqual(await app.finish(subtask >> 4), [1, subtask >> 4, returned]);
  assert.equal(app.canonical.view().getBigUint64(512 + 8 + (bits / 8) * 4 + 8, true), 5n);
  await app.finish(app.statRoot() >> 4);
  assert.deepEqual([...app.canonical.bytes(512, 1), app.canonical.bytes(520, 1)[0]], [1, errors.noEntry]);
  assert.deepEqual(app.failures, []);
});

test("a file that opens after C# stopped waiting is disposed", async () => {
  let open;
  let disposed = 0;
  const app = program(32, () => [[{ openAt: () => new Promise((...settle) => { open = settle; }) }, "/"]]);
  const cancel = () => app.waits.subtasks.cancel(app.openAt("a") >> 4);
  assert.equal(cancel(), 4);
  open[0]({ [disposal]() { disposed++; } });
  assert.equal(cancel(), 4);
  open[1](failed("no-entry"));
  for (const late of [{}, undefined]) {
    assert.equal(cancel(), 4);
    open[0](late);
  }
  await turn();
  assert.deepEqual([disposed, app.failures], [1, []]);
});

test("the app hears once that C# let go of a file, and of the rest when the session closes", () => {
  const disposed = [];
  const directory = (name, key = disposal) => ({ openAt: (_flags, path) => directory(path), [key]() { disposed.push(name); } });
  const app = program(32, () => [[directory("root", Symbol.for("dispose")), "/"]]);
  app.call.dropDescriptor(app.open("a"));
  app.open("b");
  assert.deepEqual(disposed, ["a"]);
  app.host.closing.forEach(close => close());
  assert.deepEqual(disposed, ["a", "b", "root"]);
});

test("an app's dispose that fails ends the session, and the others still run", () => {
  const cause = new Error("stuck");
  let disposed = 0;
  const bad = { [disposal]() { disposed++; throw cause; } };
  const app = program(32, () => [[bad, "/"], [bad, "/a"], [bad, "/b"]]);
  const message = "wasi:filesystem/types [Symbol.dispose] failed: stuck";
  assert.throws(() => app.call.dropDescriptor(app.root), { message, cause });
  app.host.closing.forEach(close => close());
  assert.deepEqual([disposed, app.failures.map(failure => failure.message)], [3, [message, message, message]]);
});

test("a mistake in the app's files ends the session", async () => {
  const cause = new Error("no disk");
  const thrown = program(32, () => [[{ stat() { throw cause; } }, "/"]]);
  assert.throws(() => thrown.statRoot(), { message: "wasi:filesystem/types stat failed: no disk", cause });
  assert.throws(() => program(32, () => [[{}, "/"]]).statRoot(), { message: /^wasi:filesystem\/types stat failed: .*not a function/ });
  assert.throws(() => program(32, () => { throw cause; }), { message: "wasi:filesystem/preopens getDirectories failed: no disk" });
  const wrong = Object.assign(new Error("x"), { payload: { tag: "gone" } });
  for (const answer of [async () => { throw cause; }, async () => { throw wrong; }, async () => ({})]) {
    const app = program(32, () => [[{ stat: answer }, "/"]]);
    app.statRoot();
    await turn();
    assert.match(app.failures[0].message, /^wasi:filesystem\/types stat failed: /);
  }
  assert.throws(() => program(32, () => [[undefined, "/"]]), { message: /getDirectories failed: it returned undefined, not a descriptor$/ });
  for (const val of [{ tag: "gone" }, "gone"]) {
    const ending = program(32, () => [[{ readViaStream: () => [[], { tag: "err", val }] }, "/"]]);
    assert.throws(() => ending.startRead(ending.root), { message: /readViaStream failed: .*gone.* is not \{ tag \} with an error-code/ });
  }
});

// Contents that come later, in the forms a source may have.
onEachPointerSize("C# waits for contents and entries that come later", async bits => {
  const entry = { type: { tag: "regular-file" }, name: "a" };
  const app = program(bits, () => [[{
    contents: () => new ReadableStream({
      start(controller) {
        for (const chunk of [new Uint8Array(0), Uint8Array.of(1, 2, 3)]) controller.enqueue(chunk);
        controller.close();
      },
    }),
    readViaStream() { return [this.contents(), Promise.resolve(ok)]; },
    async *entries() { yield entry; },
    readDirectory() { return [this.entries(), (async () => { throw failed("access"); })()]; },
  }, "/"]]);
  const { stream, future } = app.startRead(app.root);
  const readTwo = () => app.call.readFileStream(stream, app.core(buffer), app.core(2));
  assert.equal(readTwo(), -1);
  assert.deepEqual(await app.finish(stream), [2, stream, 2 << 4]);
  assert.deepEqual([readTwo(), ...app.canonical.bytes(buffer, 1)], [1 << 4, 3]);
  assert.equal(readTwo(), -1);
  assert.deepEqual(await app.finish(stream), [2, stream, 1]);
  assert.equal(readTwo(), 1);
  assert.equal(app.readFuture(future), "ok");

  app.call.readDirectory(app.root, app.core(512));
  const [entries, ending] = [512, 516].map(address => app.canonical.view().getInt32(address, true));
  assert.equal(app.call.readOutcome(ending, app.core(600)), -1);
  assert.deepEqual(await app.finish(ending), [4, ending, 0]);
  assert.deepEqual([...app.canonical.bytes(600, 1), app.canonical.bytes(600 + bits / 8, 1)[0]], [1, 0]);
  app.call.readDirectoryStream(entries, app.core(buffer), app.core(4));
  assert.deepEqual(await app.finish(entries), [2, entries, 1 << 4]);
  app.call.readDirectory(app.root, app.core(512));
  const again = app.canonical.view().getInt32(512, true);
  app.call.readDirectoryStream(again, app.core(buffer), app.core(0));
  assert.deepEqual(await app.finish(again), [2, again, 0]);
  assert.equal(app.call.readDirectoryStream(again, app.core(buffer), app.core(1)), 1 << 4);
  assert.deepEqual(app.failures, []);
});

test("C# that stops waiting leaves the contents to its next read", async () => {
  let arrive;
  let returned = 0;
  const source = { next: () => new Promise(resolve => { arrive = resolve; }), async return() { returned++; } };
  const app = program(32, () => [[{ readViaStream: () => [{ [Symbol.asyncIterator]: () => source }, new Promise(() => {})] }, "/"]]);
  const { stream, future } = app.startRead(app.root);
  const readOne = () => app.call.readFileStream(stream, buffer, 1);
  assert.equal(readOne(), -1);
  assert.equal(app.call.cancelReadStream(stream), 2);
  assert.equal(readOne(), -1);
  assert.equal(app.call.cancelReadStream(stream), 2);
  arrive({ done: false, value: 5 });
  await turn();
  assert.deepEqual([readOne(), app.canonical.bytes(buffer, 1)[0]], [1 << 4, 5]);
  app.call.dropReadStream(stream);
  app.call.dropOutcome(future);
  app.startRead(app.root);
  app.host.closing.forEach(close => close());
  await turn();
  assert.deepEqual([returned, app.failures], [2, []]);
});

test("C# that stops an operation keeps what it had got", async () => {
  const chunks = async function* () { yield Uint8Array.of(7); };
  const app = program(32, () => [[{
    readViaStream: () => [chunks(), Promise.resolve(ok)],
    writeViaStream: () => new Promise(() => {}),
  }, "/"]]);
  const { stream, future } = app.startRead(app.root);
  assert.equal(app.call.readFileStream(stream, buffer, 1), -1);
  await turn();
  assert.deepEqual([app.call.cancelReadStream(stream), app.canonical.bytes(buffer, 1)[0]], [1 << 4, 7]);

  const { future: early } = app.startRead(app.root);
  assert.equal(app.call.readOutcome(early, 600), -1);
  await turn();
  assert.equal(app.call.cancelOutcome(early), 0);
  assert.equal(app.readFuture(future), "ok");

  const written = Number(app.call.createWriteStream() & 0xffff_ffffn);
  const ending = app.call.writeFile(app.root, written, 0n);
  app.call.endWriteStream(written);
  assert.equal(app.call.readOutcome(ending, 600), -1);
  assert.equal(app.call.cancelOutcome(ending), 2);
  app.call.dropOutcome(ending);
  assert.deepEqual(app.failures, []);
});

test("a source that fails ends the session", async () => {
  const cause = new Error("lost");
  const failing = { async next() { throw cause; }, async return() { throw cause; } };
  const app = program(32, () => [[{ readViaStream: () => [{ [Symbol.asyncIterator]: () => failing }, Promise.reject(cause)] }, "/"]]);
  const { stream } = app.startRead(app.root);
  app.call.readFileStream(stream, buffer, 1);
  await turn();
  app.call.dropReadStream(stream);
  await turn();
  assert.deepEqual(app.failures.map(({ message }) => message), Array(3).fill("wasi:filesystem/types readViaStream failed: lost"));
  const sync = program(32, () => [[{ readViaStream: () => [["text"], ok] }, "/"]]);
  assert.throws(() => sync.read(sync.root, 0n), { message: /readViaStream failed: a byte stream's source must yield bytes/ });
});

test("the app may answer a write later, and reads what C# wrote either way", async () => {
  const seen = [];
  const app = program(32, () => [[{
    async writeViaStream(data, offset) {
      for await (const chunk of data) seen.push([offset, ...chunk]);
      return ok;
    },
  }, "/"]]);
  const stream = Number(app.call.createWriteStream() & 0xffff_ffffn);
  const future = app.call.writeFile(app.root, stream, 4n);
  app.canonical.bytes(buffer, 2).set([8, 9]);
  app.call.writeFileStream(stream, buffer, 2);
  assert.deepEqual(seen, []);
  app.call.endWriteStream(stream);
  assert.equal(app.call.readOutcome(future, 600), -1);
  assert.deepEqual(await app.finish(future), [4, future, 0]);
  assert.deepEqual([seen, app.readFuture(future)], [[[4n, 8, 9]], "ok"]);
  // Streams C# made and never gave a file. It may leave one open.
  app.call.createWriteStream();
  app.call.endWriteStream(Number(app.call.createWriteStream() & 0xffff_ffffn));
  app.host.closing.forEach(close => close());
  assert.deepEqual(app.failures, []);
});
