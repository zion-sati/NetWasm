// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import test from "node:test";

import { createRawComponentModel } from "./raw-component-model.mjs";
import { createSyncFuture, createSyncStream, readSyncDrain } from "./sync-values.mjs";

const bytes = Object.freeze({ align: 1, bytes: true, lift() {}, lower() {}, size: 1 });
const u32 = Object.freeze({
  align: 4,
  bytes: false,
  lift: (memory, address) => new DataView(memory.buffer).getUint32(address, true),
  lower: (memory, address, value) => new DataView(memory.buffer).setUint32(address, value, true),
  size: 4,
});

function instance(pages = 1) {
  const memory = new WebAssembly.Memory({ initial: pages });
  const model = createRawComponentModel({ memory: () => memory });
  const view = () => new DataView(memory.buffer);
  const write = (address, values) => new Uint8Array(memory.buffer, address, values.length).set(values);
  const read = (address, length) => [...new Uint8Array(memory.buffer, address, length)];
  const event = address => [view().getUint32(address, true), view().getUint32(address + 4, true)];
  const split = packed => [Number(packed & 0xffffffffn), Number(packed >> 32n)];
  return { memory, model, view, write, read, event, split };
}

const settle = () => new Promise(resolve => setTimeout(resolve, 0));

test("standard output: the guest writes a stream the host reads", async () => {
  const { model, write, split } = instance();
  const [readable, writable] = split(model.stream.new(bytes));
  const reader = model.liftStream(readable);
  write(100, [1, 2, 3]);
  assert.equal(model.stream.write(bytes, writable, 100, 3), (3 << 4) | 0);
  assert.deepEqual([...(await reader.read({ count: 64 })).value], [1, 2, 3]);
  const pending = reader.next();
  write(100, [4]);
  model.stream.write(bytes, writable, 100, 1);
  assert.deepEqual([...(await pending).value], [4]);
  model.stream.dropWritable(writable);
  assert.deepEqual(await reader.read(), { done: true, value: undefined });
  assert.equal(reader[Symbol.asyncIterator](), reader);

  const [other, otherWritable] = split(model.stream.new(bytes));
  const gone = model.liftStream(other);
  await gone.return();
  assert.equal(model.stream.write(bytes, otherWritable, 100, 1), 1);
  gone[Symbol.dispose]();
});

test("a file's contents: the guest reads a stream the host supplies", async () => {
  const { model, read, event } = instance();
  const set = model.root["[waitable-set-new]"]();

  const sync = model.lowerStream([Uint8Array.of(1, 2, 3), [4]], bytes);
  assert.equal(model.stream.read(bytes, sync, 200, 2), (2 << 4) | 0);
  assert.deepEqual(read(200, 2), [1, 2]);
  assert.equal(model.stream.read(bytes, sync, 200, 8), (2 << 4) | 0);
  assert.deepEqual(read(200, 2), [3, 4]);
  assert.equal(model.stream.read(bytes, sync, 200, 8), 1);
  model.stream.dropReadable(sync);

  async function* chunks() { yield Uint8Array.of(7, 8); yield []; yield Uint8Array.of(9); }
  const asynchronous = model.lowerStream(chunks(), bytes);
  model.root["[waitable-join]"](asynchronous, set);
  assert.equal(model.stream.read(bytes, asynchronous, 300, 4), 0xffffffff);
  assert.throws(() => model.stream.read(bytes, asynchronous, 300, 4), /already pending/);
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, 0), 2);
  assert.deepEqual(event(0), [asynchronous, (2 << 4) | 0]);
  assert.deepEqual(read(300, 2), [7, 8]);
  assert.equal(model.stream.read(bytes, asynchronous, 300, 4), 0xffffffff);
  await settle();
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, 0), 2);
  assert.deepEqual(event(0), [asynchronous, (1 << 4) | 0]);
  assert.equal(model.stream.read(bytes, asynchronous, 300, 4), 0xffffffff);
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, 0), 2);
  assert.deepEqual(event(0), [asynchronous, 1]);

  let cancelled = false;
  const reader = new ReadableStream({ pull() {}, cancel() { cancelled = true; } });
  const web = model.lowerStream(reader, bytes);
  assert.equal(model.stream.read(bytes, web, 300, 4), 0xffffffff);
  assert.equal(model.stream.cancelRead(web), 2);
  assert.throws(() => model.stream.cancelRead(web), /no stream read/);
  model.stream.dropReadable(web);
  await settle();
  assert.equal(cancelled, true);
  const refusing = model.lowerStream(new ReadableStream({ cancel() { throw new Error("busy"); } }), bytes);
  model.stream.dropReadable(refusing);
  await settle();

  assert.throws(() => model.lowerStream(1, bytes), /must be an iterable/);
});

test("a byte stream's source yields bytes, arrays of them or buffers", async () => {
  const buffer = Uint8Array.of(0, 5, 6, 7, 0).buffer;
  const items = [1, [2, 3], Uint8Array.of(4), new DataView(buffer, 1, 2), new Uint8Array(buffer, 3, 1), 255,
    Uint8Array.of(8, 9).buffer, [], new ArrayBuffer(0), 0];
  const expected = [1, 2, 3, 4, 5, 6, 7, 255, 8, 9, 0];
  // At once, and as a browser's stream that yields one byte at a time does.
  for (const source of [items, (async function* () { yield* items; })()]) {
    const { model, read, event } = instance();
    const set = model.root["[waitable-set-new]"]();
    const stream = model.lowerStream(source, bytes);
    model.root["[waitable-join]"](stream, set);
    const seen = [];
    for (let turn = 0; turn < 64 && seen.length < expected.length; turn++) {
      let packed = model.stream.read(bytes, stream, 100, 64);
      if (packed === 0xffffffff) {
        while (model.root["[waitable-set-poll]"](set, 0) === 0) await settle();
        packed = event(0)[1];
      }
      seen.push(...read(100, packed >>> 4));
    }
    assert.deepEqual(seen, expected);
  }
});

test("a byte stream's source that yields anything else fails", async () => {
  for (const item of [256, -1, 1.5, "a", null, undefined, true, 1n, {}, [1, 256], ["a"], [[1]], new Set([1])]) {
    let returned = 0;
    const source = iterate => ({ [iterate]: () => ({ next: () => ({ done: false, value: item }), return: () => { returned++; } }) });
    const synchronous = instance();
    const sync = synchronous.model.lowerStream(source(Symbol.iterator), bytes);
    assert.throws(() => synchronous.model.stream.read(bytes, sync, 100, 4), /must yield bytes/);

    // The read that waits can't complete, so the instance fails with the reason, and the source is ended once.
    const { model } = instance();
    const set = model.root["[waitable-set-new]"]();
    const later = model.lowerStream(source(Symbol.asyncIterator), bytes);
    assert.equal(model.stream.read(bytes, later, 100, 4), 0xffffffff);
    await assert.rejects(model.drive(2 | (set << 4), () => 0), /must yield bytes/);
    assert.equal(returned, 1);
    model.close?.();
    assert.equal(returned, 1);
  }
});

test("a failed source that can't be ended keeps the first reason", async () => {
  for (const end of [() => { throw new Error("no end"); }, () => Promise.reject(new Error("no end"))]) {
    const { model } = instance();
    const set = model.root["[waitable-set-new]"]();
    const source = { [Symbol.asyncIterator]: () => ({ next: () => ({ done: false, value: "a" }), return: end }) };
    assert.equal(model.stream.read(bytes, model.lowerStream(source, bytes), 100, 4), 0xffffffff);
    await assert.rejects(model.drive(2 | (set << 4), () => 0), /must yield bytes/);
    await settle();
  }
});

test("a source that throws fails the instance", async () => {
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  const failing = async function* () { yield [1]; throw new Error("the source broke"); };
  const source = model.lowerStream(failing(), bytes);
  assert.equal(model.stream.read(bytes, source, 100, 4), 0xffffffff);
  await settle();
  assert.equal(model.stream.read(bytes, source, 100, 4), 0xffffffff);
  await assert.rejects(model.drive(2 | (set << 4), () => 0), /the source broke/);
});

test("a source that throws after the guest stopped reading is ignored", async () => {
  const { model } = instance();
  let reject;
  const source = { [Symbol.asyncIterator]: () => ({ next: () => new Promise((_, fail) => { reject = fail; }) }) };
  const abandoned = model.lowerStream(source, bytes);
  assert.equal(model.stream.read(bytes, abandoned, 100, 4), 0xffffffff);
  await settle();
  model.stream.dropReadable(abandoned);
  reject(new Error("the connection was closed"));
  await settle();
  assert.equal(await model.drive(0, () => 0), undefined);
});

test("a stream item its codec refuses fails the instance", async () => {
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  const refusing = { ...u32, lower() { throw new TypeError("not a number"); } };
  const later = model.lowerStream((async function* () { yield "a"; })(), refusing);
  assert.equal(model.stream.read(refusing, later, 100, 4), 0xffffffff);
  await assert.rejects(model.drive(2 | (set << 4), () => 0), /not a number/);
});

test("a wait without an event ends the operation it was for", async () => {
  const { model, write, read, event } = instance();
  const set = model.root["[waitable-set-new]"]();
  // As the guest's synchronous APIs wait: join, wait, leave.
  const waitInVain = (waitable, address) => {
    model.root["[waitable-join]"](waitable, set);
    assert.equal(model.root["[waitable-set-wait]"](set, 0), 0);
    model.root["[waitable-join]"](waitable, 0);
    write(address, [9, 9, 9, 9]);
  };
  const later = () => Promise.withResolvers();

  const chunk = later();
  const stream = model.lowerStream((async function* () { yield await chunk.promise; })(), bytes);
  assert.equal(model.stream.read(bytes, stream, 100, 4), 0xffffffff);
  waitInVain(stream, 100);
  chunk.resolve(Uint8Array.of(1, 2, 3));
  await settle();
  assert.deepEqual(read(100, 4), [9, 9, 9, 9]);
  // The data waits for the next read.
  assert.equal(model.stream.read(bytes, stream, 200, 4), (3 << 4) | 0);
  assert.deepEqual(read(200, 3), [1, 2, 3]);

  const value = later();
  const future = model.lowerFuture(value.promise, u32);
  assert.equal(model.future.read(u32, future, 100), 0xffffffff);
  waitInVain(future, 100);
  value.resolve(5);
  await settle();
  assert.deepEqual(read(100, 4), [9, 9, 9, 9]);
  assert.equal(model.future.read(u32, future, 200), 0);
  assert.deepEqual(event(200)[0], 5);

  const result = later();
  const status = model.callAsync(() => result.promise, answer => write(100, answer));
  assert.equal(status & 0xf, 1);
  waitInVain(status >>> 4, 100);
  result.resolve([1, 2, 3, 4]);
  await settle();
  assert.deepEqual(read(100, 4), [9, 9, 9, 9]);
  model.root["[subtask-drop]"](status >>> 4);
});

test("pending host reads end when the guest drops its end or the host disposes its reader", async () => {
  const { model, read, split } = instance();
  const [readable, writable] = split(model.stream.new(bytes));
  const reader = model.liftStream(readable);
  const pending = reader.read();
  model.stream.dropWritable(writable);
  assert.deepEqual(await pending, { done: true, value: undefined });

  const [other] = split(model.stream.new(bytes));
  const disposed = model.liftStream(other);
  const waiting = disposed.read();
  disposed[Symbol.dispose]();
  assert.deepEqual(await waiting, { done: true, value: undefined });

  const [ownReadable] = split(model.stream.new(bytes));
  assert.equal(model.stream.read(bytes, ownReadable, 0, 1), 0xffffffff);

  let returned = false;
  function* chunks() {
    try { yield Uint8Array.of(1); yield Uint8Array.of(2); } finally { returned = true; }
  }
  const sync = model.lowerStream(chunks(), bytes);
  assert.equal(model.stream.read(bytes, sync, 0, 1), (1 << 4) | 0);
  model.stream.dropReadable(sync);
  assert.equal(returned, true);

  const web = model.lowerStream(new ReadableStream({
    start(controller) { controller.enqueue(Uint8Array.of(5, 6)); controller.close(); },
  }), bytes);
  const set = model.root["[waitable-set-new]"]();
  model.root["[waitable-join]"](web, set);
  assert.equal(model.stream.read(bytes, web, 50, 4), 0xffffffff);
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, 0), 2);
  assert.deepEqual(read(50, 2), [5, 6]);
});

test("streams of records lift and lower each element through the codec", async () => {
  const { model, view, split } = instance();
  const [readable, writable] = split(model.stream.new(u32));
  const reader = model.liftStream(readable);
  view().setUint32(400, 11, true);
  view().setUint32(404, 22, true);
  model.stream.write(u32, writable, 400, 2);
  assert.deepEqual((await reader.read()).value, [11, 22]);

  const lowered = model.lowerStream([33, 44, 55], u32);
  assert.equal(model.stream.read(u32, lowered, 500, 2), (2 << 4) | 0);
  assert.deepEqual([view().getUint32(500, true), view().getUint32(504, true)], [33, 44]);
  assert.equal(model.stream.read(u32, lowered, 500, 3), (1 << 4) | 0);
  assert.equal(view().getUint32(500, true), 55);
  assert.equal(model.stream.read(u32, lowered, 500, 3), 1);
});

test("futures settle in both directions", async () => {
  const { model, view, event, split } = instance();
  const set = model.root["[waitable-set-new]"]();
  let resolve;
  const later = model.lowerFuture(new Promise(done => { resolve = done; }), u32);
  model.root["[waitable-join]"](later, set);
  assert.equal(model.future.read(u32, later, 600), 0xffffffff);
  resolve(77);
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, 0), 4);
  assert.deepEqual(event(0), [later, 0]);
  assert.equal(view().getUint32(600, true), 77);
  const ready = model.lowerFuture(Promise.resolve(5), u32);
  await settle();
  assert.equal(model.future.read(u32, ready, 600), 0);
  assert.equal(view().getUint32(600, true), 5);
  model.future.dropReadable(ready);

  const cancelled = model.lowerFuture(new Promise(() => {}), u32);
  model.future.read(u32, cancelled, 600);
  assert.equal(model.future.cancelRead(cancelled), 2);

  const [readable, writable] = split(model.future.new(u32));
  const value = model.liftFuture(readable);
  view().setUint32(700, 9, true);
  assert.equal(model.future.write(u32, writable, 700), 0);
  model.future.dropWritable(writable);
  assert.equal(await value, 9);

  const [early, earlyWritable] = split(model.future.new(u32));
  view().setUint32(700, 10, true);
  model.future.write(u32, earlyWritable, 700);
  assert.equal(await model.liftFuture(early), 10);

  const [gone, goneWritable] = split(model.future.new(u32));
  model.future.dropReadable(gone);
  assert.equal(model.future.write(u32, goneWritable, 700), 1);
  const [, unwritten] = split(model.future.new(u32));
  assert.throws(() => model.future.dropWritable(unwritten), /before it was written/);
  assert.throws(() => model.future.cancelWrite(goneWritable), /no future write/);
});

// A synchronous provider's results reach the guest without a wait: its future is computed when
// the guest reads it, its stream pulled at once, and a stream the guest writes drained at once.
test("a synchronous provider's futures and streams complete at once", async () => {
  const { model, view, event, write, read, split } = instance();
  const set = model.root["[waitable-set-new]"]();
  let computed = 0;
  const known = model.lowerFuture(createSyncFuture(() => ++computed + 40), u32);
  assert.equal(computed, 0);
  assert.equal(model.future.read(u32, known, 600), 0);
  assert.equal(view().getUint32(600, true), 41);

  // A computation that cannot finish yet waits like any other future.
  let resolve;
  const deferred = model.lowerFuture(createSyncFuture(() => new Promise(done => { resolve = done; })), u32);
  model.root["[waitable-join]"](deferred, set);
  assert.equal(model.future.read(u32, deferred, 600), 0xffffffff);
  resolve(9);
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, 0), 4);
  assert.deepEqual(event(0), [deferred, 0]);
  assert.equal(view().getUint32(600, true), 9);

  // A source with both iterators is pulled synchronously.
  const both = model.lowerStream(createSyncStream([Uint8Array.of(5, 6)][Symbol.iterator]()), bytes);
  assert.equal(model.stream.read(bytes, both, 200, 8), (2 << 4) | 0);
  assert.deepEqual(read(200, 2), [5, 6]);

  const [readable, writable] = split(model.stream.new(bytes));
  const drain = readSyncDrain(model.liftStream(readable));
  assert.equal(drain(), undefined);
  write(100, [7, 8]);
  model.stream.write(bytes, writable, 100, 2);
  assert.deepEqual([...drain()], [7, 8]);
  model.stream.dropWritable(writable);
  assert.equal(drain(), null);
  assert.equal(readSyncDrain({}), null);
  assert.throws(() => createSyncFuture(null), /needs a computation/);
});

test("async-lowered host calls return at once or through their subtask", async () => {
  const { model, event } = instance();
  const delivered = [];
  assert.equal(model.callAsync(() => 3, value => delivered.push(value)), 2);
  const set = model.root["[waitable-set-new]"]();
  let resolve;
  const status = model.callAsync(() => new Promise(done => { resolve = done; }), value => delivered.push(value));
  const subtask = status >> 4;
  assert.equal(status & 0xf, 1);
  assert.throws(() => model.root["[subtask-drop]"](subtask), /before it returns/);
  model.root["[waitable-join]"](subtask, set);
  assert.equal(model.root["[waitable-set-poll]"](set, 0), 0);
  resolve(4);
  await settle();
  assert.equal(model.root["[waitable-set-poll]"](set, 0), 1);
  assert.deepEqual(event(0), [subtask, 2]);
  assert.deepEqual(delivered, [3, 4]);
  assert.equal(model.root["[subtask-cancel]"](subtask), 2);
  model.root["[subtask-drop]"](subtask);

  let late;
  const cancelled = model.callAsync(() => new Promise(done => { late = done; }), () => assert.fail("cancelled")) >> 4;
  assert.equal(model.root["[subtask-cancel]"](cancelled), 4);
  model.root["[subtask-drop]"](cancelled);
  late(1);
  await settle();
  assert.throws(() => model.root["[subtask-drop]"](cancelled), /invalid Component Model handle/);
});

// The work of a call that ends early stops, once, and how it then settles changes nothing.
const endings = {
  "the guest cancels": (model, subtask) => {
    assert.equal(model.root["[subtask-cancel]"](subtask), 4);
    assert.equal(model.root["[subtask-cancel]"](subtask), 4);
  },
  "a wait in the middle of a call ends": (model, subtask) => {
    const set = model.root["[waitable-set-new]"]();
    model.root["[waitable-join]"](subtask, set);
    assert.equal(model.root["[waitable-set-wait]"](set, 0), 0);
  },
  "the closed instance leaves": model => model.close(),
};
for (const [name, end] of Object.entries(endings)) {
  for (const key of [Symbol.dispose, Symbol.for("dispose")].filter(key => key !== undefined)) {
    test(`a call ${name} stops its work through ${String(key)}`, async () => {
      const { model } = instance();
      const stopped = [];
      let reject;
      const work = new Promise((_, fail) => { reject = fail; });
      work[key] = function() { stopped.push(this === work); };
      const subtask = model.callAsync(() => work, () => assert.fail("delivered")) >> 4;
      end(model, subtask);
      assert.deepEqual(stopped, [true]);
      reject(new Error("aborted"));
      await settle();
      if (!name.includes("closed")) assert.equal(model.callAsync(() => 1, () => {}), 2);
      assert.deepEqual(stopped, [true]);
    });
  }
}

test("a call that returned has no work to stop", async () => {
  const { model } = instance();
  const work = Promise.resolve(1);
  work[Symbol.for("dispose")] = () => assert.fail("stopped");
  const subtask = model.callAsync(() => work, () => {}) >> 4;
  await settle();
  assert.equal(model.root["[subtask-cancel]"](subtask), 2);
  model.close();
});

// The guest has not heard of a read that finished: cancelling it gives its result, and no event follows.
test("a cancelled read that finished gives its result", async () => {
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  let arrive;
  const readable = model.lowerStream({
    [Symbol.asyncIterator]: () => ({ next: () => new Promise(resolve => { arrive = resolve; }), return: async () => ({}) }),
  }, bytes);
  model.root["[waitable-join]"](readable, set);
  assert.equal(model.stream.read(bytes, readable, 600, 4) | 0, -1);
  await settle();
  arrive({ done: false, value: Uint8Array.of(7, 8) });
  await settle();
  assert.equal(model.stream.cancelRead(readable), 2 << 4);
  assert.equal(model.root["[waitable-set-poll]"](set, 0), 0);
  assert.throws(() => model.stream.cancelRead(readable), /no stream read/);

  let settleFuture;
  const future = model.lowerFuture(new Promise(resolve => { settleFuture = resolve; }), u32);
  assert.equal(model.future.read(u32, future, 600) | 0, -1);
  settleFuture(5);
  await settle();
  assert.equal(model.future.cancelRead(future), 0);
});

test("waitable sets join, leave and report events in the order they occur", async () => {
  const { model, event } = instance();
  const first = model.root["[waitable-set-new]"]();
  const second = model.root["[waitable-set-new]"]();
  const subtask = model.callAsync(() => Promise.resolve(1), () => {}) >> 4;
  await settle();
  model.root["[waitable-join]"](subtask, first);
  model.root["[waitable-join]"](subtask, second);
  assert.equal(model.root["[waitable-set-poll]"](first, 0), 0);
  model.root["[waitable-join]"](subtask, 0);
  assert.equal(model.root["[waitable-set-poll]"](second, 0), 0);
  assert.equal(model.root["[waitable-set-wait]"](second, 0), 0);
  assert.deepEqual(event(0), [0, 0]);
  model.root["[waitable-join]"](subtask, first);
  assert.throws(() => model.root["[waitable-set-drop]"](first), /still has members/);
  assert.equal(model.root["[waitable-set-wait]"](first, 0), 1);
  assert.deepEqual(event(0), [subtask, 2]);
  model.root["[subtask-drop]"](subtask);
  model.root["[waitable-set-drop]"](first);
  assert.throws(() => model.root["[waitable-join]"](99, second), /invalid Component Model handle 99/);
  assert.throws(() => model.root["[waitable-join]"](second, second), /invalid/);
  assert.equal(model.root["[thread-yield]"](), 0);
  model.root["[backpressure-inc]"]();
  model.root["[backpressure-dec]"]();
  model.root["[context-set-0]"](42);
  assert.equal(model.root["[context-get-0]"](), 42);
});

// Every Component Model built-in CoreLib imports from $root has a raw provider: a raw program that
// imported [thread-yield], which the host lacked, failed to instantiate.
test("the raw host provides every $root built-in CoreLib imports", () => {
  const coreLib = new URL("../../NetWasm.CoreLib/", import.meta.url);
  const imported = new Set();
  for (const file of readdirSync(coreLib, { recursive: true })) {
    if (!String(file).endsWith(".cs")) continue;
    for (const match of readFileSync(new URL(String(file), coreLib), "utf8")
      .matchAll(/ComponentBuiltIn\("\$root", "([^"]+)"\)/gu)) {
      imported.add(match[1]);
    }
  }
  assert.ok(imported.has("[thread-yield]"));
  const { model } = instance();
  assert.deepEqual([...imported].filter(name => typeof model.root[name] !== "function"), []);
});

// A set reports the members that have an event without visiting the rest: idle waits, such as
// open connections' reads, made each event cost time in proportion to them.
test("taking an event costs the same however many members wait", async () => {
  const { model, event } = instance();
  const set = model.root["[waitable-set-new]"]();
  const idle = 100_000;
  const active = 20_000;
  for (let index = 0; index < idle; index++) {
    model.root["[waitable-join]"](model.callAsync(() => new Promise(() => {}), () => {}) >> 4, set);
  }
  const subtasks = [];
  for (let index = 0; index < active; index++) {
    const subtask = model.callAsync(() => Promise.resolve(index), () => {}) >> 4;
    model.root["[waitable-join]"](subtask, set);
    subtasks.push(subtask);
  }
  await settle();
  const start = performance.now();
  for (const subtask of subtasks) {
    assert.equal(model.root["[waitable-set-poll]"](set, 0), 1);
    assert.deepEqual(event(0), [subtask, 2]);
    model.root["[waitable-join]"](subtask, 0);
    model.root["[subtask-drop]"](subtask);
  }
  assert.ok(performance.now() - start < 1000, `took ${performance.now() - start} ms`);
  assert.equal(model.root["[waitable-set-poll]"](set, 0), 0);
});

// The host reads what the guest wrote in order: shifting a queue of many writes, or copying
// the rest of a large chunk the guest reads a little at a time, cost time in proportion to
// what was left.
test("streams move each chunk and byte once however much is queued", async () => {
  const { model, write, read, split } = instance();
  const [readable, writable] = split(model.stream.new(bytes));
  const reader = model.liftStream(readable);
  const writes = 200_000;
  let start = performance.now();
  for (let index = 0; index < writes; index++) {
    write(100, [index & 0xff]);
    model.stream.write(bytes, writable, 100, 1);
  }
  let sum = 0;
  for (let index = 0; index < writes; index++) sum += (await reader.next()).value[0];
  assert.ok(performance.now() - start < 2000, `took ${performance.now() - start} ms`);
  assert.equal(sum, Array.from({ length: writes }, (_, index) => index & 0xff).reduce((a, b) => a + b));
  model.stream.dropWritable(writable);
  assert.deepEqual(await reader.next(), { done: true, value: undefined });

  const large = new Uint8Array(32 * 1024 * 1024).map((_, index) => index & 0xff);
  const supplied = model.lowerStream([large], bytes);
  start = performance.now();
  let offset = 0;
  for (;;) {
    const status = model.stream.read(bytes, supplied, 1000, 4096);
    if (status === 1) break;
    const length = status >> 4;
    assert.equal(read(1000, 1)[0], offset & 0xff);
    offset += length;
  }
  assert.ok(performance.now() - start < 2000, `took ${performance.now() - start} ms`);
  assert.equal(offset, large.length);
});

test("drives a callback-lifted export through its events until it exits", async () => {
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  let resolve;
  const subtask = model.callAsync(() => new Promise(done => { resolve = done; }), () => {}) >> 4;
  model.root["[waitable-join]"](subtask, set);
  const seen = [];
  const codes = [1, 3 | (set << 4), 0];
  const driving = model.drive(2 | (set << 4), (...value) => {
    seen.push(value);
    return codes.shift();
  });
  setTimeout(() => resolve(0), 1);
  await driving;
  assert.deepEqual(seen, [[1, subtask, 2], [0, 0, 0], [0, 0, 0]]);
  await assert.rejects(model.drive(7, () => 0), /invalid callback code 7/);
});

// Task.Yield's continuation runs after the host's own turn: the loop reports YIELD with its waitable set, and the
// callback comes after work the host had queued, with an event of that set if one is ready by then.
test("a YIELD gives the host's event loop a turn, then hands over a ready event of the set it names", async () => {
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  const subtask = model.callAsync(() => Promise.resolve(0), () => {}) >> 4;
  model.root["[waitable-join]"](subtask, set);
  const order = [];
  setImmediate(() => order.push("host"));
  const seen = [];
  await model.drive(1 | (set << 4), (...value) => {
    order.push("callback");
    seen.push(value);
    return seen.length === 1 ? 1 : 0;
  });
  assert.deepEqual(order, ["host", "callback", "callback"]);
  assert.deepEqual(seen, [[1, subtask, 2], [0, 0, 0]]);
});

test("a wake gives a waiting callback a turn without an event", async () => {
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  const seen = [];
  const codes = [2 | (set << 4), 0];
  const driving = model.drive(2 | (set << 4), (...value) => {
    seen.push(value);
    return codes.shift();
  });
  setTimeout(() => model.wake(), 1);
  await new Promise(resolve => setTimeout(resolve, 5));
  assert.deepEqual(seen, [[0, 0, 0]]);
  model.wake();
  await driving;
  assert.deepEqual(seen, [[0, 0, 0], [0, 0, 0]]);
});

test("a host call that rejects or a lowering that throws fails the driven export", async () => {
  for (const [start, deliver] of [
    [() => Promise.reject(new Error("host failed")), () => {}],
    [() => Promise.resolve(1), () => { throw new Error("host failed"); }],
  ]) {
    const { model } = instance();
    const set = model.root["[waitable-set-new]"]();
    model.callAsync(start, deliver);
    await assert.rejects(model.drive(2 | (set << 4), () => 0), /host failed/);
    assert.throws(() => model.callAsync(() => 1, () => {}), /host failed/);
  }
  const { model } = instance();
  const set = model.root["[waitable-set-new]"]();
  const failing = model.lowerFuture(Promise.reject("refused"), u32);
  model.future.read(u32, failing, 0);
  await assert.rejects(model.drive(2 | (set << 4), () => 0), /refused/);
  const lowering = instance();
  const throwing = { ...u32, lower() { throw new Error("lowering"); } };
  const future = lowering.model.lowerFuture(Promise.resolve(1), throwing);
  lowering.model.future.read(throwing, future, 0);
  await settle();
  await assert.rejects(lowering.model.drive(2, () => 0), /lowering/);
});

test("closing ends the guest's open streams and rejects waits", async () => {
  const { model, split } = instance();
  const set = model.root["[waitable-set-new]"]();
  const [readable] = split(model.stream.new(bytes));
  const reader = model.liftStream(readable);
  let returned = false;
  model.lowerStream({ [Symbol.asyncIterator]: () => ({ next: () => new Promise(() => {}), return() { returned = true; } }) }, bytes);
  const pendingRead = reader.read();
  const waiting = model.drive(2 | (set << 4), () => 0);
  model.close();
  model.close();
  assert.deepEqual(await pendingRead, { done: true, value: undefined });
  assert.equal(returned, true);
  await assert.rejects(waiting, /closed/);
  assert.throws(() => model.callAsync(() => 1, () => {}), /closed/);
});

test("rejects invalid options, codecs and handles", () => {
  for (const options of [null, {}, { memory: 1 }]) {
    assert.throws(() => createRawComponentModel(options), TypeError);
  }
  const { model } = instance();
  for (const codec of [null, {}, { ...bytes, size: -1 }, { ...bytes, align: 0 }, { ...bytes, bytes: 1 },
    { ...bytes, lift: null }, { ...bytes, extra: 1 }]) {
    assert.throws(() => model.stream.new(codec), TypeError);
  }
  assert.throws(() => model.stream.write(bytes, 5, 0, 1), /invalid Component Model handle/);
  const [, writable] = [0, Number(model.stream.new(bytes) >> 32n)];
  assert.throws(() => model.stream.cancelWrite(writable), /no stream write/);
});

// A wasm32 guest passes an address at 2 GiB or above as a negative i32; memories reach 4 GiB.
const high = 0x8000_0100;
const signed = address => address | 0;

test("the built-ins take a wasm32 guest's addresses at 2 GiB and above", async () => {
  const { model, view, write, read, event, split } = instance(32_769);
  const [readable, writable] = split(model.stream.new(bytes));
  const reader = model.liftStream(readable);
  write(high, [1, 2, 3]);
  assert.equal(model.stream.write(bytes, writable, signed(high), 3), (3 << 4) | 0);
  assert.deepEqual([...(await reader.read({ count: 64 })).value], [1, 2, 3]);

  const lowered = model.lowerStream([33, 44], u32);
  assert.equal(model.stream.read(u32, lowered, signed(high + 16), 2), (2 << 4) | 0);
  assert.deepEqual([view().getUint32(high + 16, true), view().getUint32(high + 20, true)], [33, 44]);

  const set = model.root["[waitable-set-new]"]();
  async function* chunks() { yield Uint8Array.of(7, 8); }
  const asynchronous = model.lowerStream(chunks(), bytes);
  model.root["[waitable-join]"](asynchronous, set);
  assert.equal(model.stream.read(bytes, asynchronous, signed(high + 32), 4), 0xffffffff);
  await settle();
  assert.equal(model.root["[waitable-set-wait]"](set, signed(high + 48)), 2);
  assert.deepEqual(event(high + 48), [asynchronous, (2 << 4) | 0]);
  assert.deepEqual(read(high + 32, 2), [7, 8]);

  const [future, futureWritable] = split(model.future.new(u32));
  const value = model.liftFuture(future);
  view().setUint32(high + 64, 9, true);
  assert.equal(model.future.write(u32, futureWritable, signed(high + 64)), 0);
  model.future.dropWritable(futureWritable);
  assert.equal(await value, 9);
  let resolve;
  const later = model.lowerFuture(new Promise(done => { resolve = done; }), u32);
  model.root["[waitable-join]"](later, set);
  assert.equal(model.future.read(u32, later, signed(high + 80)), 0xffffffff);
  resolve(77);
  await settle();
  assert.equal(model.root["[waitable-set-poll]"](set, signed(high + 48)), 4);
  assert.deepEqual(event(high + 48), [later, 0]);
  assert.equal(view().getUint32(high + 80, true), 77);
  const ready = model.lowerFuture(Promise.resolve(5), u32);
  await settle();
  assert.equal(model.future.read(u32, ready, signed(high + 96)), 0);
  assert.equal(view().getUint32(high + 96, true), 5);
});
