// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { fileURLToPath } from "node:url";
import { runInNewContext } from "node:vm";

const file = fileURLToPath(new URL("./netwasm-hot-reload.js", import.meta.url));
const script = readFileSync(file, "utf8");

const encoder = new TextEncoder();
const section = (id, ...content) => [id, content.length, ...content];
const text = value => { const bytes = encoder.encode(value); return [bytes.length, ...bytes]; };
const custom = (name, content) => section(0, ...text(name), ...encoder.encode(content));
const module = (...sections) => Uint8Array.from([0, 0x61, 0x73, 0x6d, 1, 0, 0, 0, ...sections.flat()]);

// A program of a hot-reload build: a mutable global that holds the number of its last patch.
const program = (build, name = "App") => module(
  section(6, 1, 0x7f, 1, 0x41, 0, 0x0b),
  section(7, 1, ...text("last"), 3, 0),
  custom("netwasm.hotreload.build", JSON.stringify({ program: name, build })));

// The same with update handlers, which add 100 to the number.
const programWithHandlers = build => module(
  section(1, 1, 0x60, 0, 0),
  section(3, 1, 0),
  section(6, 1, 0x7f, 1, 0x41, 0, 0x0b),
  section(7, 2, ...text("last"), 3, 0, ...text("netwasm.hotreload.updated"), 0, 0),
  section(10, 1, 10, 0, 0x23, 0, 0x41, 0xe4, 0, 0x6a, 0x24, 0, 0x0b),
  custom("netwasm.hotreload.build", JSON.stringify({ program: "App", build })));

// A patch that writes its number into the program's global as it starts.
const patch = (number, from, build, name = "App") => module(
  section(1, 1, 0x60, 0, 0),
  section(2, 1, ...text("netwasm.hotreload"), ...text("last"), 3, 0x7f, 1),
  section(3, 1, 0),
  section(8, 0),
  section(10, 1, 6, 0, 0x41, number, 0x24, 0, 0x0b),
  custom("netwasm.hotreload.build", JSON.stringify({ program: name, build, from })));

// A site of a page, or none, and its workers: the script runs in each, joined by one channel.
function createSite(patches = {}) {
  const channels = [];
  const site = { reloads: 0, reasons: [], errors: [], events: null };
  const run = globals => {
    // The script replaces functions of its own WebAssembly object.
    const wasm = Object.create(WebAssembly, {
      Instance: { value: WebAssembly.Instance, writable: true },
      instantiate: { value: WebAssembly.instantiate, writable: true },
      instantiateStreaming: { value: async (source, imports) => WebAssembly.instantiate(await (await source).arrayBuffer(), imports), writable: true },
    });
    runInNewContext(script, {
      WebAssembly: wasm, TextDecoder, URL, console: { info: line => site.reasons.push(line), error: line => site.errors.push(line) },
      BroadcastChannel: class {
        constructor(name) { assert.equal(name, "netwasm-hot-reload"); channels.push(this); }
        postMessage(data) {
          for (const channel of channels) if (channel !== this) channel.onmessage({ data: structuredClone(data) });
        }
      },
      fetch: async url => new Response(patches[url] ?? "Not found"),
      ...globals,
    }, { filename: file });
    return wasm;
  };
  site.openPage = () => run({
    document: { currentScript: { src: "http://localhost:5080/_netwasm/hot-reload.js?version=5" } },
    location: { reload: () => { site.reloads++; } },
    EventSource: class {
      constructor(url) { site.url = url; site.events = this; this.listeners = {}; }
      addEventListener(name, listener) { this.listeners[name] = listener; }
    },
  });
  site.openWorker = () => run({});
  site.patch = async (id, ...urls) => {
    site.events.listeners.patch({ data: JSON.stringify(urls), lastEventId: String(id) });
    await new Promise(resolve => setTimeout(resolve, 30));
  };
  return site;
}

const last = instance => instance.exports.last.value;

test("a page's program takes each edit in order, however it was started", async () => {
  const site = createSite({ one: patch(1, "a", "b"), two: patch(2, "b", "c") });
  const wasm = site.openPage();
  assert.equal(site.url, "/_netwasm/events?version=5");
  const started = [
    (await wasm.instantiate(program("a"))).instance,
    await wasm.instantiate(await WebAssembly.compile(program("a")), {}),
    (await wasm.instantiateStreaming(Promise.resolve(new Response(program("a"))))).instance,
    new wasm.Instance(new WebAssembly.Module(program("a"))),
  ];
  assert.ok(started[3] instanceof wasm.Instance);
  await site.patch(6, "one");
  assert.deepEqual(started.map(last), [1, 1, 1, 1]);
  await site.patch(7, "two");
  assert.deepEqual(started.map(last), [2, 2, 2, 2]);
  // A change that arrives again, or late, is no change.
  await site.patch(7, "one");
  await site.patch(6, "one");
  assert.deepEqual(started.map(last), [2, 2, 2, 2]);
  // One that started from the newest build already has the edits.
  const late = (await wasm.instantiate(program("c"))).instance;
  await site.patch(8, "two");
  assert.equal(last(late), 0);
  assert.equal(site.reloads, 0);
});

test("a program's update handlers run once it has the edit", async () => {
  const site = createSite({ one: patch(1, "a", "b"), two: patch(2, "b", "c") });
  const started = (await site.openPage().instantiate(programWithHandlers("a"))).instance;
  await site.patch(6, "one");
  assert.equal(last(started), 101);
  await site.patch(7, "two");
  assert.equal(last(started), 102);
  assert.equal(site.reloads, 0);
});

test("a host that lacks an import of a hot-reload build is told which", async () => {
  const site = createSite();
  const wasm = site.openPage();
  const needs = (...sections) => new WebAssembly.Module(module(
    section(2, 2, ...text("wasi:random"), ...text("seed"), 3, 0x7f, 0, ...text("env"), ...text("size"), 3, 0x7f, 0), ...sections));
  const app = needs(custom("netwasm.hotreload.build", JSON.stringify({ program: "App", build: "a" })));

  await assert.rejects(wasm.instantiate(app, { env: { size: 1 } }));
  assert.throws(() => new wasm.Instance(app));
  await wasm.instantiate(app, { env: { size: 1 }, "wasi:random": { seed: 0 } });
  // Another build's failure is its own.
  await assert.rejects(wasm.instantiate(needs(), {}));
  await assert.rejects(wasm.instantiate(undefined));

  const told = names => `NetWasm: the app's host does not supply what the hot-reload build of App imports: ${names}. ` +
    "Supply it, or set the NetWasmHotReload property to false.";
  assert.deepEqual(site.errors, [told("wasi:random seed"), told("wasi:random seed, env size")]);
});

test("an edit reaches the programs of its own project only", async () => {
  const site = createSite({ one: patch(1, "a", "b"), sum: patch(3, "x", "y", "Sum") });
  const wasm = site.openPage();
  const app = (await wasm.instantiate(program("a"))).instance;
  const sum = (await wasm.instantiate(program("x", "Sum"))).instance;
  const library = await wasm.instantiate(module());
  assert.ok(library.instance);
  await site.patch(6, "one");
  assert.deepEqual([last(app), last(sum)], [1, 0]);
  await site.patch(7, "sum");
  assert.deepEqual([last(app), last(sum)], [1, 3]);
  assert.equal(site.reloads, 0);
});

test("a page passes each edit to its workers", async () => {
  const site = createSite({ one: patch(1, "a", "b"), other: patch(1, "z", "c") });
  site.openPage();
  const worker = site.openWorker();
  const started = (await worker.instantiate(program("a"))).instance;
  await site.patch(6, "one");
  assert.equal(last(started), 1);
  assert.equal(site.reloads, 0);
  await site.patch(7, "other");
  assert.equal(site.reloads, 1);
  assert.deepEqual(site.reasons, ["NetWasm reloads the page: App is not at the build the edit was made to"]);
});

test("what cannot take an edit has the page load again", async () => {
  const site = createSite({ one: patch(1, "a", "b") });
  const wasm = site.openPage();
  site.events.listeners.reload();
  assert.equal(site.reloads, 1);
  await site.patch(6, "one");
  assert.deepEqual(site.reasons, ["NetWasm reloads the page: the program had not started before the edit"]);

  await wasm.instantiate(program("b"));
  await site.patch(7, "one");
  assert.equal(site.reloads, 2);
  await wasm.instantiate(program("a"));
  assert.equal(site.reasons.at(-1), "NetWasm reloads the page: App started from an older build");
  await site.patch(8, "missing");
  assert.equal(site.reloads, 4);
  assert.match(site.reasons.at(-1), /WebAssembly/u);
});
