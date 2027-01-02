// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { createRuntimeContractImports } from "./runtime-contract-imports.mjs";
import { registerRuntimeTypes } from "../NetWasm.Compiler.Tests/Correctness/runtime-type-table.cjs";

const [modulePath, target] = process.argv.slice(2);
assert.ok(target === "wasm32" || target === "wasm64");
await verify(modulePath, target === "wasm64");
console.log(JSON.stringify({ target, passed: 1, failed: 0 }));

async function verify(path, memory64) {
  const bytes = await readFile(path);
  const module = await WebAssembly.compile(bytes);
  assert.equal(WebAssembly.Module.imports(module).some(({ module }) =>
    module === "wasi_snapshot_preview1" || module === "wasi_unstable"), false,
  "Preview 1 imports are forbidden");
  const imports = {
    ...createRuntimeContractImports(memory64 ? "wasm64" : "wasm32",
      () => instance.exports.memory),
    "netwasm.application.v1": {
      "netwasm.filter": () => 0,
      "netwasm.finalize": () => {},
    },
  };
  const instance = await WebAssembly.instantiate(module, imports);
  const runtime = instance.exports;
  const address = value => memory64 ? BigInt(value) : value;
  const number = value => Number(value);
  const headerSize = memory64 ? 8 : 4;
  const stringLayoutSize = memory64 ? 16 : 8;
  const exceptionSize = headerSize * 2;
  const stringTypeId = 5;
  const exceptionTypeId = 6;

  runtime.initialize(address(0), 16);
  registerType(stringTypeId, stringLayoutSize);
  registerType(exceptionTypeId, exceptionSize);
  runtime.stack_trace_initialize(headerSize, stringTypeId);

  const symbol = "Fixture.Leaf";
  const symbolAddress = runtime.native_alloc(address(symbol.length * 2));
  const symbolView = new DataView(runtime.memory.buffer);
  for (let index = 0; index < symbol.length; index++) {
    symbolView.setUint16(number(symbolAddress) + index * 2,
      symbol.charCodeAt(index), true);
  }
  runtime.stack_trace_register_symbol(2, symbolAddress, symbol.length);
  const replacement = "Replaced";
  const replacementAddress = runtime.native_alloc(address(replacement.length * 2));
  for (let index = 0; index < replacement.length; index++) {
    symbolView.setUint16(number(replacementAddress) + index * 2,
      replacement.charCodeAt(index), true);
  }
  runtime.stack_trace_register_symbol(2, replacementAddress, replacement.length);

  const exception = runtime.allocate(address(exceptionSize), exceptionTypeId);
  runtime.stack_trace_frame_enter(1);
  runtime.stack_trace_frame_enter(2);
  runtime.stack_trace_frame_location(2, 2);
  runtime.begin_throw(exception);

  assert.equal(readTrace(exception), "at Fixture.Leaf\nat method#1");

  runtime.begin_rethrow(exception);
  assert.equal(readTrace(exception), "at Fixture.Leaf\nat method#1");

  const freshException = runtime.allocate(address(exceptionSize), exceptionTypeId);
  runtime.begin_rethrow(freshException);
  assert.equal(readTrace(freshException), "at Fixture.Leaf\nat method#1");

  runtime.stack_trace_frame_leave(2);
  runtime.begin_throw(exception);
  assert.equal(readTrace(exception), "at method#1");
  runtime.stack_trace_frame_leave(1);

  const locationException = runtime.allocate(address(exceptionSize), exceptionTypeId);
  runtime.stack_trace_frame_enter(4);
  runtime.stack_trace_frame_location(4, 7);
  runtime.begin_throw(locationException);
  assert.equal(readTrace(locationException), "at method#7");
  runtime.stack_trace_frame_leave(4);

  const allocationFailure = runtime.allocate(address(exceptionSize), exceptionTypeId);
  runtime.stack_trace_frame_enter(3);
  runtime.test_fail_next_allocation();
  runtime.begin_throw(allocationFailure);
  assert.equal(runtime.exception_get_active(), allocationFailure);
  assert.equal(readTraceAddress(allocationFailure), address(0));
  runtime.stack_trace_frame_leave(3);

  function registerType(typeId, size) {
    registerRuntimeTypes(runtime, [{ type: typeId, size }], address);
  }

  function readTrace(owner) {
    const trace = readTraceAddress(owner);
    assert.notEqual(trace, address(0));
    const view = new DataView(runtime.memory.buffer);
    const traceAddress = number(trace);
    const length = view.getUint32(traceAddress + headerSize, true);
    const characters = new Array(length);
    for (let index = 0; index < length; index++) {
      characters[index] = view.getUint16(
        traceAddress + headerSize + 4 + index * 2,
        true);
    }
    return String.fromCharCode(...characters);
  }

  function readTraceAddress(owner) {
    const view = new DataView(runtime.memory.buffer);
    const slot = number(owner) + headerSize;
    return memory64
      ? view.getBigUint64(slot, true)
      : view.getUint32(slot, true);
  }
}
