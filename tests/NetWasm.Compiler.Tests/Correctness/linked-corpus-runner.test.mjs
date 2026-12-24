// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import test from "node:test";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { pathToFileURL } from "node:url";
import {
  linkedCorpusCliDependencies,
  linkedCorpusProgramDependencies,
  runLinkedCorpusCli,
  runLinkedCorpusMain,
} from "./linked-corpus-runner.mjs";

test("CLI reads, runs and writes exactly one response in order", async () => {
  const request = { id: 1 };
  const response = { id: 2 };
  const calls = [];
  await runLinkedCorpusCli(["request", "response"], {
    async readRequest(path) { calls.push(["read", path]); return request; },
    async run(value) { calls.push(["run", value]); return response; },
    async writeResponse(path, value) { calls.push(["write", path, value]); },
  });
  assert.deepEqual(calls, [
    ["read", "request"], ["run", request], ["write", "response", response],
  ]);
});

test("CLI rejects invalid arguments before dependencies", async () => {
  for (const args of [null, [], ["one"], ["", "two"], ["one", null], ["one", "two", "three"]]) {
    let called = false;
    await assert.rejects(runLinkedCorpusCli(args, {
      readRequest: async () => { called = true; },
      run: async () => { called = true; },
      writeResponse: async () => { called = true; },
    }), TypeError);
    assert.equal(called, false);
  }
});

test("CLI preserves the first dependency failure and stops", async () => {
  const cause = new Error("sentinel");
  for (const failedStage of ["read", "run", "write"]) {
    const calls = [];
    await assert.rejects(runLinkedCorpusCli(["request", "response"], {
      async readRequest() { calls.push("read"); if (failedStage === "read") throw cause; return {}; },
      async run() { calls.push("run"); if (failedStage === "run") throw cause; return {}; },
      async writeResponse() { calls.push("write"); if (failedStage === "write") throw cause; },
    }), error => error === cause);
    assert.equal(calls.at(-1), failedStage);
    assert.equal(calls.length, ["read", "run", "write"].indexOf(failedStage) + 1);
  }
});

test("default filesystem adapters preserve JSON and binary bytes", async () => {
  const directory = await mkdtemp(join(tmpdir(), "netwasm-linked-cli-"));
  try {
    const requestPath = join(directory, "request.json");
    const responsePath = join(directory, "response.json");
    const binaryPath = join(directory, "module.wasm");
    await writeFile(requestPath, JSON.stringify({ id: 1 }));
    await writeFile(binaryPath, new Uint8Array([0, 97, 115, 109, 1, 0, 0, 0]));
    await runLinkedCorpusCli([requestPath, responsePath], {
      run: async request => ({ id: request.id + 1 }),
    });
    assert.deepEqual(JSON.parse(await readFile(responsePath, "utf8")), { id: 2 });
    assert.deepEqual(Array.from(await linkedCorpusProgramDependencies.readBinary(binaryPath)),
      [0, 97, 115, 109, 1, 0, 0, 0]);
    assert.deepEqual(await linkedCorpusProgramDependencies.readText(requestPath),
      JSON.stringify({ id: 1 }));
    const module = await linkedCorpusProgramDependencies.compileModule(
      await linkedCorpusProgramDependencies.readBinary(binaryPath));
    assert.deepEqual(linkedCorpusProgramDependencies.listImports(module), []);
    assert.deepEqual(linkedCorpusProgramDependencies.listExports(module), []);
    assert.equal(linkedCorpusProgramDependencies.hash(new Uint8Array()),
      "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
  } finally {
    await rm(directory, { recursive: true });
  }
});

test("main-module adapter runs only the matching executable", async () => {
  const calls = [];
  const path = join(tmpdir(), "linked-corpus-runner.mjs");
  const request = { moduleUrl: pathToFileURL(path).href, executablePath: path,
    args: ["request", "response"], run: async args => calls.push(args) };
  await runLinkedCorpusMain(request);
  await runLinkedCorpusMain({ ...request, moduleUrl: "file:///different.mjs" });
  await runLinkedCorpusMain({ ...request, executablePath: "" });
  assert.deepEqual(calls, [["request", "response"]]);
});

test("runtime composition supplies WASI 0.3 contracts and the clock for both widths", () => {
  for (const target of ["wasm32", "wasm64"]) {
    const prefix = target === "wasm64" ? "cm64p2" : "cm32p2";
    const modules = linkedCorpusProgramDependencies.createRuntimeImports(
      target, () => { throw new Error("the clock needs no memory"); }, () => ({}));
    const now = modules[`${prefix}|wasi:clocks/monotonic-clock@0.3`].now();
    assert.equal(typeof now, "bigint");
    const status = modules["wasi:clocks/monotonic-clock@0.3.2"]["[async-lower]wait-for"](0n);
    assert.equal(status & 15, 1);
    assert.ok(modules[`${prefix}|wasi:cli/environment@0.3`]);
    assert.equal(typeof modules[`${prefix}|wasi:clocks/system-clock@0.3`].now, "function");
    assert.equal(typeof modules.$root["[waitable-set-new]"], "function");
    // Without a sidecar no directory is preopened: get-directories lists none.
    const memory = { buffer: new ArrayBuffer(64) };
    const empty = linkedCorpusProgramDependencies.createRuntimeImports(target, () => memory, () => ({}));
    empty[`${prefix}|wasi:filesystem/preopens@0.3`]["get-directories"](target === "wasm64" ? 8n : 8);
    assert.deepEqual([...new Uint8Array(memory.buffer, 8, 16)], new Array(16).fill(0));
  }
});

test("runtime composition sends the program's standard output and error to the process's for both widths", () => {
  const written = [];
  const original = { stdout: process.stdout.write, stderr: process.stderr.write };
  process.stdout.write = bytes => { written.push(["stdout", Buffer.from(bytes).toString()]); return true; };
  process.stderr.write = bytes => { written.push(["stderr", Buffer.from(bytes).toString()]); return true; };
  try {
    for (const target of ["wasm32", "wasm64"]) {
      const prefix = target === "wasm64" ? "cm64p2" : "cm32p2";
      const memory = { buffer: new ArrayBuffer(64) };
      new Uint8Array(memory.buffer).set(new TextEncoder().encode(target), 16);
      const modules = linkedCorpusProgramDependencies.createRuntimeImports(target, () => memory, () => ({}));
      for (const stream of ["stdout", "stderr"]) {
        const handles = modules[`wasi:cli/${stream}@0.3.2`]["[stream-new-0]write-via-stream"]();
        modules[`${prefix}|wasi:cli/${stream}@0.3`]["write-via-stream"](Number(handles & 0xffffffffn));
        modules[`wasi:cli/${stream}@0.3.2`]["[async-lower][stream-write-0]write-via-stream"](
          Number(handles >> 32n), 16, target.length);
      }
    }
  } finally {
    process.stdout.write = original.stdout;
    process.stderr.write = original.stderr;
  }
  assert.deepEqual(written, [["stdout", "wasm32"], ["stderr", "wasm32"], ["stdout", "wasm64"], ["stderr", "wasm64"]]);
});

test("runtime composition mounts a program's sidecar under /netwasm-sidecars for both widths", () => {
  for (const target of ["wasm32", "wasm64"]) {
    const prefix = target === "wasm64" ? "cm64p2" : "cm32p2";
    const allocations = [];
    const modules = linkedCorpusProgramDependencies.createRuntimeImports(
      target, () => ({ buffer: new ArrayBuffer(65536) }), () => ({
        component_realloc(...args) { allocations.push(args); return target === "wasm64" ? 1024n : 1024; },
      }), { fileName: "App.wasm.method-symbols", bytes: new Uint8Array([1, 2, 3]) });
    assert.ok(modules[`${prefix}|wasi:filesystem/types@0.3`]);
    assert.ok(modules[`${prefix}|wasi:clocks/monotonic-clock@0.3`]);
    // Listing the preopened directory lowers its path and the list into the program's memory, through the
    // program's own allocator, with the target's address width.
    modules[`${prefix}|wasi:filesystem/preopens@0.3`]["get-directories"](target === "wasm64" ? 8n : 8);
    const width = target === "wasm64" ? 8 : 4;
    assert.deepEqual(allocations.map(([, , alignment, size]) => [Number(alignment), Number(size)]),
      [[1, "/netwasm-sidecars".length], [width, width * 3]]);
    assert.ok(allocations.every(([original, oldSize]) =>
      typeof original === (target === "wasm64" ? "bigint" : "number") && Number(original) === 0 && Number(oldSize) === 0));
  }
});
