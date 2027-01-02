// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createGeneratedRawStrategy } from "./generated-raw-strategy.mjs";
import { collectingErrors, commandModules, createTestCommand } from "./host-command.test-support.mjs";

const metadata = Object.freeze({
  abiVersion: 2, bindingIdentities: [], requiredCapabilities: [], target: "wasm32",
  witSourceFingerprint: `sha256:${"1".repeat(64)}`,
});
const adapter = { rawAdapterMetadata: metadata, createAdapter: () => ({ imports: {}, metadata }) };
const typeSymbols = new Uint8Array(1);

async function execute({ change = {}, functions = {}, request = {}, sharedReads } = {}) {
  const seen = { asked: [] };
  const loadArtifacts = async asked => {
    seen.asked.push(asked);
    return {
      adapter, diagnosticArtifacts: { typeSymbols }, loadPiece: async () => "piece", module: await WebAssembly.compile(commandModules.adapted),
      pieces: [{ name: "App.reports.lazy.wasm" }], stackTraceSymbols: [], symbolFiles: { typeNames: typeSymbols }, ...change.loaded,
    };
  };
  const program = {
    ...createTestCommand({ functions: { run: () => 1, resume: () => 0, code: () => 5, ...functions }, seen }),
    createWasiImports: (host, wasi) => { seen.root = wasi.createImports(host).$root; return {}; },
    ...change.program,
  };
  const run = createGeneratedRawStrategy({ loadArtifacts: change.loadArtifacts ?? loadArtifacts, program });
  const { result, errors } = await collectingErrors(() => run({
    artifacts: ["artifacts"], prepareInterop: () => ({ modules: { app: {} }, output: { reportImmediate() {}, reportEnriched() {} } }),
    providers: {}, sharedReads, ...request,
  }));
  return { errors, result, seen };
}

test("runs Main in the program's own host", async () => {
  const { result, seen } = await execute();
  assert.deepEqual([result.completionKind, result.exitCode], ["normal", 5]);
  assert.deepEqual(seen.asked, [{ artifacts: ["artifacts"], signal: null }]);
  assert.deepEqual(seen.context.modules, { app: {} });
  assert.deepEqual(seen.host.pieceSource.files, [{ name: "App.reports.lazy.wasm" }]);
  assert.equal(await seen.host.pieceSource.load(), "piece");
  assert.equal(seen.host.symbolFiles.typeNames, typeSymbols);
});

test("a waiting Main gets the events of the adapter's calls", async () => {
  const events = [];
  const started = {};
  const { result } = await execute({
    change: { program: { createWasiImports(host, wasi) { started.root = wasi.createImports(host).$root; started.host = host; return {}; } } },
    functions: {
      run() {
        setTimeout(() => started.host.turn(), 0);
        return 2 | started.root["[waitable-set-new]"]() << 4;
      },
      resume: (_, ...event) => { events.push(event); return 0; },
    },
  });
  assert.equal(result.exitCode, 5);
  assert.deepEqual(events, [[0, 0, 0]]);
});

test("an unhandled exception is reported with the program's type names", async () => {
  const names = [];
  const output = { reportImmediate: event => names.push(event.typeId), reportEnriched: event => names.push(event.typeName) };
  const { result } = await execute({
    change: { loaded: { diagnosticArtifacts: undefined } },
    functions: { run(host) { host.reporter.reportTerminalEvent(9, "broken"); throw new WebAssembly.RuntimeError("unreachable"); } },
    request: { prepareInterop: () => ({ modules: {}, output }) },
  });
  assert.equal(result.completionKind, "managedFailure");
  assert.equal(names[0], 9);
});

test("one execution's reads of a file are shared", async () => {
  const sharedReads = {};
  const { seen } = await execute({ sharedReads });
  assert.equal(seen.asked[0].sharedReads, sharedReads);
});

test("files of another build are not run", async () => {
  const { result, errors } = await execute({ change: { program: { interfaceId: "another" } } });
  assert.deepEqual([result.completionKind, result.primaryFailure.code], ["hostFailure", "host.raw-load"]);
  assert.equal(errors.length, 1);
});

test("a run that is cancelled before Main does not start", async () => {
  const aborted = AbortSignal.abort();
  const cancelledBy = async change => {
    const controller = new AbortController();
    const { result, seen } = await execute({ change: { loadArtifacts: change(controller) }, request: { signal: controller.signal } });
    assert.equal(result.completionKind, "callerCancellation");
    assert.equal(seen.host, undefined);
  };
  assert.equal((await execute({ request: { signal: aborted } })).result.completionKind, "callerCancellation");
  await cancelledBy(controller => async () => { controller.abort(); throw new Error("stopped"); });
  await cancelledBy(controller => async () => {
    controller.abort();
    return { module: await WebAssembly.compile(commandModules.adapted) };
  });
});
