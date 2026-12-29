// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import test from "node:test";
import { createTestProgram, moduleBytes } from "./host-app.test-support.mjs";
import { createDigestDownload } from "./host-file-digest.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { createHostPage as createBrowserPage } from "./host-page-browser.mjs";
import { createHostPage as createNodePage } from "./host-page-node.mjs";
import { readOptionalStackTraceSymbols } from "./optional-symbol-sidecars.mjs";
import { readTypeSymbols } from "./symbol-sidecar-reader.mjs";
import { createSessionCollection } from "./session-collection.mjs";
import { symbolSidecar, typeSymbol } from "./symbol-sidecar-reader.test.mjs";
import { readTypeNames } from "./type-name-reader.mjs";

const bytes = moduleBytes;
const wasm = { name: "App.wasm", kind: "program", sha256: createHash("sha256").update(bytes).digest("hex") };

// A page of a program whose `call` runs the test's function, and what the page and the program saw.
function page({ browserFeatures = [], call = value => value, collectors = {}, factory, modules = {}, neverCollects = false, readStackTraceNames,
  readTypeNames: readNames } = {}) {
  const seen = { fetched: [], idle: [] };
  const createCollection = neverCollects ? undefined : session => createSessionCollection({
    collectWhenIdle: session.collectWhenIdle,
    collectWhenQuiet: session.collectWhenQuiet,
    ended: session.failure,
    quietTimer: null,
    requestIdle: callback => { seen.idle.push(callback); },
  });
  const program = { ...createTestProgram({ call, collectors, createCollection, seen }), browserFeatures };
  const createHostPage = createHostPageFactory({
    compile: value => WebAssembly.compile(value),
    createDownload: createDigestDownload((algorithm, value) => crypto.subtle.digest(algorithm, value)),
    fetch: async url => {
      seen.fetched.push(url);
      return url.endsWith("App.wasm") ? new Response(bytes) : new Response(null, { status: 404 });
    },
    ...factory,
  });
  const openPage = createHostPage({
    arguments: ["one"], baseUrl: "https://example.test/netwasm.page.mjs", environment: [{ name: "A", value: "build" }], modules, program,
    readStackTraceNames, readTypeNames: readNames,
  });
  return { seen, open: (options, request) => openPage({ exports: ["call"], files: [wasm], options, ...request }) };
}

test("open() gives the exports, close() and failure", async () => {
  const { seen, open } = page({ call: value => value * 2 });
  const app = await open();
  assert.deepEqual(Object.keys(app), ["call", "close", "failure"]);
  assert.equal(app.call(21), 42);
  assert.deepEqual(seen.fetched, ["https://example.test/App.wasm"]);
  assert.deepEqual(seen.wasi.arguments, ["one"]);
  assert.deepEqual(seen.wasi.environment, [{ name: "A", value: "build" }]);
  await app.close();
  assert.equal(await app.failure, null);
  assert.throws(() => app.call(1), /closed/);
});

test("open()'s options reach the program", async () => {
  const { seen, open } = page();
  const app = await open({
    environment: { A: "page", B: "2" }, modules: { later: { f: () => 7 } },
  });
  assert.deepEqual(seen.wasi.environment, [{ name: "A", value: "page" }, { name: "B", value: "2" }]);
  assert.equal(seen.context.modules.later.f(), 7);
  await app.close();
});

test("invalid options fail before anything is downloaded", async () => {
  const { seen, open } = page({ modules: { app: {} } });
  await assert.rejects(open({ unknown: 1 }), /'unknown' is unsupported/);
  await assert.rejects(open({ modules: { app: {} } }), /bundled and also supplied/);
  await assert.rejects(open({ environment: { A: 1 } }), /values must be strings/);
  assert.deepEqual(seen.fetched, []);
});

test("output is delivered by line, and its last part when the session ends", async () => {
  const { seen, open } = page();
  const lines = [];
  const app = await open({ stdout: line => lines.push(`out ${line}`), stderr: line => lines.push(`err ${line}`) });
  seen.wasi.stdout(Buffer.from("a\nb"));
  seen.wasi.stderr(Buffer.from("c"));
  assert.deepEqual(lines, ["out a"]);
  await app.close();
  await app.failure;
  assert.deepEqual(lines, ["out a", "out b", "err c"]);
});

test("output goes to the console without functions for it", async context => {
  const log = context.mock.method(console, "log", () => {});
  const error = context.mock.method(console, "error", () => {});
  const { seen, open } = page();
  const app = await open();
  seen.wasi.stdout(Buffer.from("out\n"));
  seen.wasi.stderr(Buffer.from("err\n"));
  assert.deepEqual([log.mock.calls[0].arguments, error.mock.calls[0].arguments], [["out"], ["err"]]);
  await app.close();
});

test("a module's notifications arrive while the session is open", async () => {
  const received = [];
  let notify;
  const { open } = page({ modules: { app: { createWorkerImports(action) { notify = action; return { f() {} }; } } } });
  const app = await open({ onNotification: value => { received.push(value.operation); } });
  notify("first");
  await Promise.resolve();
  await app.close();
  notify("late");
  await Promise.resolve();
  assert.deepEqual(received, ["first"]);
});

test("the collector gets the host's idle time after the program ran", async () => {
  let collections = 0;
  const { seen, open } = page({ collectors: { idle: () => { collections++; return 0; } } });
  const app = await open();
  assert.equal(seen.idle.length, 1);
  seen.idle.shift()();
  assert.equal(collections, 1);
  app.call(1);
  assert.equal(seen.idle.length, 1);
  seen.idle.shift()();
  // An import the program calls says that it ran too.
  seen.context.observeImport();
  assert.equal(seen.idle.length, 1);
  await app.close();
});

test("a program whose collector never collects is asked for no collection", async context => {
  const timer = context.mock.method(globalThis, "setTimeout", () => assert.fail("the host set a timer"));
  let collections = 0;
  const { seen, open } = page({ collectors: { idle: () => { collections++; return 0; } }, neverCollects: true });
  const app = await open();
  assert.equal(app.call(3), 3);
  seen.context.observeImport();
  await app.close();
  assert.equal(await app.failure, null);
  assert.deepEqual([seen.idle.length, collections, timer.mock.callCount()], [0, 0, 0]);
});

test("responses the generated module asked for with their digests are used, and those of an earlier version's module are not", async () => {
  for (const [option, fetched] of [["checked", []], ["prefetched", ["https://example.test/App.wasm"]]]) {
    const { seen, open } = page();
    const app = await open(undefined, { [option]: new Map([["https://example.test/App.wasm", Promise.resolve(new Response(bytes))]]) });
    assert.deepEqual(seen.fetched, fetched);
    await app.close();
  }
});

test("the type names are the reporter's and the program's own file", async () => {
  for (const [names, readNames] of [
    [symbolSidecar(1, [typeSymbol(5, "App.Broken")]), readTypeSymbols], [Buffer.from('{"5":"App.Broken"}'), readTypeNames],
  ]) await assertNamed(names, readNames);
});

async function assertNamed(names, readNames) {
  const file = { name: "App.wasm.type-symbols", kind: "type-names", sha256: createHash("sha256").update(names).digest("hex") };
  const { seen, open } = page({ factory: { fetch: async url => new Response(url.endsWith(".wasm") ? bytes : names) }, readTypeNames: readNames });
  const lines = [];
  const app = await open({ stderr: line => lines.push(line) }, { files: [wasm, file] });
  assert.deepEqual(seen.wasi.files.get("App.wasm.type-symbols"), new Uint8Array(names));
  seen.context.services.report_terminal_exception_v2(5, 0, 0, 0, 0);
  await app.close();
  assert.deepEqual(lines, ["Managed exception #5: <no stored message>", "Managed exception #5 type: App.Broken"]);
}

test("stack traces have the names of a good file, and an app runs without those of a bad one", async () => {
  const good = symbolSidecar(2, [{ id: 7, strings: ["App.Work()"] }]);
  for (const [names, frame, readStackTraceNames] of [
    [good, "at App.Work()", readOptionalStackTraceSymbols],
    [good.subarray(0, 40), "at method#7", readOptionalStackTraceSymbols],
    [good, "at method#7", undefined],
  ]) {
    const file = { name: "App.wasm.method-symbols", kind: "stack-trace-names", sha256: createHash("sha256").update(names).digest("hex") };
    const { seen, open } = page({
      factory: { fetch: async url => new Response(url.endsWith(".wasm") ? bytes : names) }, readStackTraceNames,
    });
    const lines = [];
    const app = await open({ stderr: line => lines.push(line) }, { files: [wasm, file] });
    const trace = "at method#7";
    new Uint16Array(seen.host.memory.buffer, 64 + 8, trace.length).set([...trace].map(letter => letter.charCodeAt(0)));
    seen.context.services.report_terminal_exception_v2(5, 0, 0, 64, trace.length);
    assert.equal(app.call(1), 1);
    await app.close();
    assert.ok(lines.includes(frame), lines.join("\n"));
  }
});

// The generated entry imports the readers that its build publishes names for. A hot-reload build always reads the sidecar.
test("no host carries the readers of names itself", async () => {
  const pending = ["host-page-browser.mjs", "host-page-node.mjs", "host-worker-browser.mjs", "host-custom.mjs", "host-command-browser.mjs"];
  const loaded = new Set(pending);
  for (const name of pending) {
    const source = await readFile(new URL(name, import.meta.url), "utf8");
    for (const [, imported] of source.matchAll(/^(?:import|export|\}) ?[^;]*?from "\.\/([^"]+)";/gmu)) {
      if (loaded.has(imported)) continue;
      loaded.add(imported);
      pending.push(imported);
    }
  }
  assert.ok(loaded.has("managed-exception-reporter.mjs"));
  assert.ok(!loaded.has("symbol-sidecar-reader.mjs"));
  assert.ok(!loaded.has("type-name-reader.mjs"));
  assert.ok(!loaded.has("optional-symbol-sidecars.mjs"));
  assert.ok(!loaded.has("stack-trace-symbol-reader.mjs"));
});

test("a piece is downloaded and checked when the program asks for it", async () => {
  const digest = createHash("sha256").update(bytes).digest("hex");
  const piece = { name: "App.reports.lazy.wasm", kind: "lazy-piece", sha256: digest };
  const answers = [new Response(bytes), new Response(Uint8Array.of(1))];
  const fetched = [];
  const { seen, open } = page({ factory: {
    fetch: async url => {
      fetched.push(url);
      return url.endsWith("App.wasm") ? new Response(bytes) : answers.shift();
    },
  } });
  const app = await open({}, { files: [wasm, piece] });
  assert.deepEqual(fetched, ["https://example.test/App.wasm"]);
  const { files, load } = seen.host.pieceSource;
  assert.deepEqual(files, [piece]);
  assert.ok(await load(piece) instanceof WebAssembly.Module);
  await assert.rejects(load(piece), /App\.reports\.lazy\.wasm is not the file this build published/);
  assert.deepEqual(fetched.slice(1), Array(2).fill("https://example.test/App.reports.lazy.wasm"));
  await app.close();
});

test("the platform compiles the program for the browser features it needs", async () => {
  const given = [];
  const features = [{ name: "a feature", probe: [] }];
  const { open } = page({ browserFeatures: features, factory: {
    compile(value, needed) { given.push(needed); return WebAssembly.compile(value); },
  } });
  await (await open()).close();
  assert.deepEqual(given, [features]);
});

test("the page's and Node.js's own platforms make the same page", () => {
  for (const createHostPage of [createBrowserPage, createNodePage]) {
    assert.equal(typeof createHostPage({ arguments: [], baseUrl: "file:///app/", environment: [], modules: {}, program: createTestProgram() }), "function");
  }
});
