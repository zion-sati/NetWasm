// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { createProgramWithoutInterop, openLinkedModule } from "./linked-module-host.mjs";

const manifest = Object.freeze({
  target: "wasm32",
  targetLayout: { stringLengthOffset: 4, stringDataOffset: 8 },
  imports: [],
  exports: [],
});

const text = value => [value.length, ...new TextEncoder().encode(value)];
const section = (id, bytes) => [id, bytes.length, ...bytes];

// (import "netwasm.host.v1" "report_terminal_exception_v2" (func (param i32 i32 i32 i32 i32)))
// (import "wasi" "read" (func (result i32)))
// (memory (export "memory") 1)
// (func (export "run") (result i32) (call 0 (i32.const 7) (i32.const 0) (i32.const 0) (i32.const 0) (i32.const 0)) (call 1))
const module = new WebAssembly.Module(new Uint8Array([
  0, 0x61, 0x73, 0x6d, 1, 0, 0, 0,
  ...section(1, [2, 0x60, 5, 0x7f, 0x7f, 0x7f, 0x7f, 0x7f, 0, 0x60, 0, 1, 0x7f]),
  ...section(2, [2, ...text("netwasm.host.v1"), ...text("report_terminal_exception_v2"), 0, 0, ...text("wasi"), ...text("read"), 0, 1]),
  ...section(3, [1, 1]),
  ...section(5, [1, 0, 1]),
  ...section(7, [2, ...text("memory"), 2, 0, ...text("run"), 0, 2]),
  ...section(10, [1, 16, 0, 0x41, 7, 0x41, 0, 0x41, 0, 0x41, 0, 0x41, 0, 0x10, 0, 0x10, 1, 0x0b]),
]));

test("a module without interop gets the caller's imports and the runtime's host functions", async () => {
  const events = [];
  const opened = await openLinkedModule({
    module, manifest, runtimeModules: { wasi: { read: () => 42 } }, reportImmediate: event => events.push(event),
  });
  assert.equal(opened.instance.exports.run(), 42);
  assert.deepEqual(events.map(event => event.typeId), [7]);
  assert.deepEqual(opened.exports, {});
  const handle = opened.handles.acquire("held");
  assert.equal(opened.handles.get(handle), "held");
  opened.dispose();
  assert.equal(opened.handles.count, 0);
});

test("a program's generated host gives its imports and exports", async () => {
  const program = {
    ...createProgramWithoutInterop(manifest),
    memoryExport: "cm32p2_memory",
    createImports: (host, { modules, services }) => ({ "netwasm.host.v1": services, wasi: modules.app }),
    createExports: host => ({ size: () => host.memory.buffer.byteLength }),
  };
  const opened = await openLinkedModule({
    module, manifest, program, runtimeModules: {}, consumerModules: { app: { read: () => 5 } }, reportImmediate() {},
  });
  assert.equal(opened.instance.exports.run(), 5);
  assert.equal(opened.exports.size(), 65536);
  opened.dispose();
});

test("the caller's turn runs after what enters the module, and a failure there is not lost", async () => {
  let turns = 0;
  const program = { ...createProgramWithoutInterop(manifest), createExports: host => host };
  const opened = await openLinkedModule({
    module, manifest, program, runtimeModules: { wasi: { read: () => 0 } }, turn: () => { turns++; },
  });
  const host = opened.exports;
  host.assertAvailable();
  host.assertDeliverable();
  host.turn();
  host.deliver(() => {});
  assert.equal(turns, 2);
  const failure = new Error("planned");
  assert.throws(() => host.deliver(() => { throw failure; }), error => error === failure);
  opened.dispose();
});

test("a program with interop needs its generated host", () => {
  const entry = { name: "add" };
  for (const interop of [{ imports: [entry] }, { exports: [entry] }, { callbacks: [entry] }])
    assert.throws(() => createProgramWithoutInterop({ ...manifest, ...interop }), /needs its generated host: .*"add"/);
});
