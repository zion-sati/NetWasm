// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import { createHostCommandFactory } from "./host-command.mjs";
import { createDigestDownload } from "./host-file-digest.mjs";
import { createHostCommand as createBrowserCommand } from "./host-command-browser.mjs";
import { collectingErrors, commandModules, createTestCommand } from "./host-command.test-support.mjs";

const describe = (name, kind, bytes) => ({ name, kind, sha256: createHash("sha256").update(bytes).digest("hex") });
const zones = Buffer.from("zones");
const served = new Map([["App.wasm", commandModules.code], ["App.wasm.tz-info", zones], ["App.1.wasm", commandModules.nothing]]);
const files = [
  describe("App.wasm", "program", commandModules.code), describe("App.wasm.tz-info", "time-zones", zones),
  describe("App.wasm.type-symbols", "type-names", zones), describe("App.1.wasm", "lazy-piece", commandModules.nothing),
];

function command({ fetched = () => undefined, main = () => 0, onFetch = () => {}, ...given } = {}) {
  const seen = { fetched: [] };
  const createHostCommand = createHostCommandFactory({
    compile: value => WebAssembly.compile(value),
    createDownload: createDigestDownload((algorithm, value) => crypto.subtle.digest(algorithm, value)),
    async fetch(url) {
      seen.fetched.push(url);
      onFetch();
      const name = url.split("/").at(-1);
      const bytes = fetched(name) ?? served.get(name);
      return bytes === undefined ? new Response(null, { status: 404 }) : new Response(bytes);
    },
  });
  const run = createHostCommand({
    arguments: ["App", "built"], baseUrl: "https://example.test/App.mjs", environment: [{ name: "A", value: "build" }], files,
    hostFiles: "the files", modules: { app: { twice: value => value * 2 } },
    program: createTestCommand({ functions: { run: () => main(seen) }, seen }), ...given,
  });
  return { run, seen };
}

test("run() loads the build's files and runs Main with the build's arguments and environment", async () => {
  const { run, seen } = command({ main: () => 4 });
  assert.equal((await run()).exitCode, 4);
  assert.deepEqual(seen.fetched, ["App.wasm", "App.wasm.tz-info", "App.wasm.type-symbols"].map(name => `https://example.test/${name}`));
  const { wasi, context, host } = seen;
  assert.deepEqual(wasi.arguments, ["App", "built"]);
  assert.deepEqual(wasi.environment, [{ name: "A", value: "build" }]);
  assert.deepEqual([...wasi.files.keys()], ["App.wasm.tz-info"]);
  assert.equal(wasi.hostFiles, "the files");
  assert.equal(context.modules.app.twice(4), 8);
  assert.equal(wasi.modules, context.modules);
  assert.ok(Math.abs(wasi.now() - Date.now()) < 60_000);
  assert.equal(wasi.random(new Uint8Array(3)).length, 3);
  assert.deepEqual(host.pieceSource.files.map(file => file.name), ["App.1.wasm"]);
  assert.ok(await host.pieceSource.load(files[3]) instanceof WebAssembly.Module);
  assert.ok(host.pieceSource.main instanceof WebAssembly.Module);
  // The build's type names could not be downloaded.
  assert.deepEqual(host.symbolFiles, { typeNames: undefined, stackTraceNames: undefined });
});

test("the program's symbols files are there for it to take", async () => {
  const names = Buffer.from("names");
  const { run, seen } = command({
    fetched: name => name.endsWith("-symbols") ? names : undefined,
    files: [files[0], describe("App.wasm.type-symbols", "type-names", names), describe("App.wasm.method-symbols", "stack-trace-names", names)],
  });
  assert.equal((await run()).exitCode, 0);
  assert.deepEqual([seen.host.symbolFiles.typeNames, seen.host.symbolFiles.stackTraceNames], [new Uint8Array(names), new Uint8Array(names)]);
});

test("a module that makes its functions for a worker works here, where nobody is notified", async () => {
  const modules = { app: { createWorkerImports: notify => ({ tell: value => notify("told", [value]) }) } };
  const { run } = command({ main: ({ context }) => { context.modules.app.tell(1); return 0; }, modules });
  assert.equal((await run()).exitCode, 0);
});

test("each run is a new program with its own arguments, environment and output", async () => {
  const { run, seen } = command({ main({ wasi }) {
    wasi.stdout(Buffer.from("a\nb"));
    wasi.stderr(Buffer.from("c"));
    return 0;
  } });
  const lines = [];
  await run({
    arguments: ["one"], environment: { A: "page", B: "2" },
    stderr: line => lines.push(`err ${line}`), stdout: line => lines.push(`out ${line}`),
  });
  const first = seen.host;
  assert.deepEqual(seen.wasi.arguments, ["App", "one"]);
  assert.deepEqual(seen.wasi.environment, [{ name: "A", value: "page" }, { name: "B", value: "2" }]);
  assert.deepEqual(lines, ["out a", "out b", "err c"]);
  await run({ arguments: [], stderr() {}, stdout() {} });
  assert.deepEqual(seen.wasi.arguments, ["App"]);
  assert.notEqual(seen.host, first);
});

test("an unhandled exception is written to standard error, with its type's name once that is known", async () => {
  const lines = [];
  const { run } = command({ main({ host }) {
    host.reporter.reportTerminalEvent(9, "broken");
    throw new WebAssembly.RuntimeError("unreachable");
  } });
  const result = await run({ stderr: line => lines.push(line) });
  assert.equal(result.completionKind, "managedFailure");
  assert.match(lines[0], /^Managed exception #9: broken$/);
});

test("stack traces have names when the build publishes them", async () => {
  for (const [readStackTraceNames, frame] of [[() => [{ id: 7, name: "App.Work()" }], "at App.Work()"], [undefined, "at method#7"]]) {
    const lines = [];
    const { run } = command({ readStackTraceNames, main({ host }) {
      host.reporter.reportTerminalEvent(9, "broken", "at method#7");
      throw new WebAssembly.RuntimeError("unreachable");
    } });
    await run({ stderr: line => lines.push(line) });
    assert.ok(lines.includes(frame), lines.join("\n"));
  }
});

test("invalid options are refused before anything is downloaded", async () => {
  const { run, seen } = command();
  await assert.rejects(run({ unknown: 1 }), /unknown run option unknown/);
  await assert.rejects(run({ arguments: [1] }), /must be an array of strings/);
  assert.deepEqual(seen.fetched, []);
});

test("a file that is missing or another build's is a load failure", async () => {
  for (const [given, detail] of [
    [{ files: [describe("Gone.wasm", "program", zones)] }, /Gone\.wasm could not be downloaded/],
    [{ files: [describe("App.wasm", "program", zones)] }, /App\.wasm is not the file this build published/],
    [{ files: [describe("App.1.wasm", "program", commandModules.nothing)] }, /no netwasm\.interface section/],
  ]) {
    const { result, errors } = await collectingErrors(() => command(given).run());
    assert.equal(result.primaryFailure.code, "host.raw-load");
    assert.match(result.primaryFailure.detail, detail);
    assert.equal(errors.length, 1);
  }
});

test("a run cancelled before Main starts nothing", async () => {
  const before = command();
  assert.equal((await before.run({ signal: AbortSignal.abort() })).primaryFailure.code, "caller.cancelled");
  assert.deepEqual(before.seen.fetched, []);
  for (const given of [{}, { files: [describe("Gone.wasm", "program", zones)] }]) {
    const controller = new AbortController();
    const during = command({ ...given, main: () => assert.fail("Main ran"), onFetch: () => controller.abort() });
    assert.equal((await during.run({ signal: controller.signal })).completionKind, "callerCancellation");
  }
});

test("the browser's host loads with the browser's own functions", async () => {
  const { result } = await collectingErrors(createBrowserCommand({
    arguments: ["App"], baseUrl: "data:,", environment: [], files, modules: {}, program: { createModules: () => () => ({}) },
  }));
  assert.equal(result.primaryFailure.code, "host.raw-load");
});
