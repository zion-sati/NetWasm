// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from 'node:assert/strict';
import fs from 'node:fs';
import { createOutputStreamImports } from './output-stream-imports.mjs';
import { createRuntimeContractImports } from './runtime-contract-imports.mjs';

const [modulePath, target, collectionMode = 'normal'] = process.argv.slice(2);
assert.ok(modulePath);
assert.ok(target === 'wasm32' || target === 'wasm64');
assert.ok(collectionMode === 'normal' || collectionMode === 'forced');
const addressSize = target === 'wasm64' ? 8 : 4;
const address = value => addressSize === 8 ? BigInt(value) : Number(value);
const prefix = addressSize === 8 ? 'cm64p2' : 'cm32p2';
const module = await WebAssembly.compile(fs.readFileSync(modulePath));
assert.equal(WebAssembly.Module.imports(module).some(entry =>
  /wasi_snapshot_preview1|wasi_unstable/.test(entry.module)), false);
const cases = [
  { environment: {} },
  { environment: { BEFORE: 'value', MIDDLE: '1', AFTER: 'value' } },
  { environment: { EMPTY: '' } },
  { environment: { UNICODE: 'caf\u00e9=\u6c34', EMPTY: '', LAST: '0' } },
];

const startupCases = cases.flatMap(entry => [
  { ...entry, earlyAllocation: false },
  { ...entry, earlyAllocation: true },
]);
for (const { environment, earlyAllocation } of startupCases) {
  const encoded = Object.entries(environment).map(([key, value]) =>
    [new TextEncoder().encode(key), new TextEncoder().encode(value)]);
  let instance;
  let valueReads = 0;
  let stderrReads = 0;
  const output = [];
  function writeSize(address, value) {
    const view = new DataView(instance.exports.memory.buffer);
    if (addressSize === 8) view.setBigUint64(Number(address), BigInt(value), true);
    else view.setUint32(Number(address), value, true);
  }
  function unexpected() {
    assert.fail('Unexpected runtime host call');
  }
  function allocate(size, alignment) {
    if (size === 0) return alignment;
    const pointer = instance.exports.component_realloc(
      address(0), address(0), address(alignment), address(size));
    assert.notEqual(pointer, address(0));
    return Number(pointer);
  }
  const runtimeImports = createRuntimeContractImports(target, () => instance.exports.memory);
  // WASI 0.3 standard error: the runtime opens one stream for it and writes each report to that stream.
  const outputs = createOutputStreamImports(target, () => instance.exports.memory, unexpected,
    bytes => output.push(new TextDecoder().decode(bytes)));
  const writeStderr = outputs[`${prefix}|wasi:cli/stderr@0.3`]['write-via-stream'];
  instance = await WebAssembly.instantiate(module, {
    ...runtimeImports,
    ...outputs,
    [`${prefix}|wasi:cli/stderr@0.3`]: {
      'write-via-stream'(readable) { ++stderrReads; return writeStderr(readable); },
    },
    [`${prefix}|wasi:cli/environment@0.3`]: {
      'get-environment'(result) {
        ++valueReads;
        const pointers = allocate(encoded.length * addressSize * 4, addressSize);
        for (let index = 0; index < encoded.length; ++index) {
          for (let field = 0; field < 2; ++field) {
            const bytes = encoded[index][field];
            const pointer = allocate(bytes.length, 1);
            if (bytes.length !== 0) {
              new Uint8Array(instance.exports.memory.buffer).set(bytes, pointer);
            }
            const offset = pointers + (index * 4 + field * 2) * addressSize;
            writeSize(offset, pointer);
            writeSize(offset + addressSize, bytes.length);
          }
        }
        writeSize(result, pointers);
        writeSize(Number(result) + addressSize, encoded.length);
      },
    },
  });
  assert.equal(instance.exports.component_realloc(
    address(1), address(0), address(1), address(0)), address(0));
  assert.equal(instance.exports.test_component_active_allocation_count(), 0);
  let early;
  if (earlyAllocation) {
    assert.doesNotThrow(() => { early = allocate(19, 16); },
      'canonical allocation before initialization');
    new Uint8Array(instance.exports.memory.buffer, early, 19).fill(0x5a);
  }
  assert.equal(instance.exports.test_component_active_allocation_count(), Number(earlyAllocation));
  assert.equal(valueReads, 0);
  const staticDataEnd = address(65536);
  assert.doesNotThrow(() => instance.exports.initialize(staticDataEnd, 1, 1),
    'runtime initialization through Preview 2');
  assert.equal(valueReads, 1);
  assert.equal(instance.exports.test_component_active_allocation_count(), Number(earlyAllocation));
  if (earlyAllocation) {
    assert.deepEqual([...new Uint8Array(instance.exports.memory.buffer, early, 19)],
      Array(19).fill(0x5a));
  }
  const collectionsBeforeLateAllocation = instance.exports.gc_get_metric(0);
  const late = allocate(29, 16);
  if (collectionMode === 'forced') {
    assert.ok(BigInt(instance.exports.gc_get_metric(0)) > BigInt(collectionsBeforeLateAllocation));
  }
  assert.equal(instance.exports.test_component_active_allocation_count(), 1 + Number(earlyAllocation));
  new Uint8Array(instance.exports.memory.buffer, late, 29).fill(0xc3);
  instance.exports.collect();
  assert.deepEqual([...new Uint8Array(instance.exports.memory.buffer, late, 29)],
    Array(29).fill(0xc3));
  if (earlyAllocation) {
    assert.deepEqual([...new Uint8Array(instance.exports.memory.buffer, early, 19)],
      Array(19).fill(0x5a));
  }
  if (earlyAllocation) instance.exports.component_free(address(early));
  instance.exports.component_free(address(late));
  assert.equal(instance.exports.test_component_active_allocation_count(), 0);
  const before = instance.exports.gc_get_metric(0);
  instance.exports.collect();
  const after = instance.exports.gc_get_metric(0);
  assert.ok(BigInt(after) > BigInt(before));
  instance.exports.initialize(staticDataEnd, 1, 1);
  assert.equal(valueReads, 1);
  instance.exports.report_unobserved_task_exception();
  instance.exports.report_unobserved_task_exception();
  instance.exports.report_unhandled_exception();
  instance.exports.report_dispatch_miss();
  assert.equal(stderrReads, 1);
  assert.equal(output.join(''),
    'NetWasm: an unobserved managed Task exception was finalized\n'.repeat(2) +
    'NetWasm: unhandled exception. Build with NetWasmStructuredDiagnostics set to true ' +
    'to report its type, message and stack trace.\n' +
    'Process terminated. A call reached an object, delegate or function pointer whose type does not match the type ' +
    'the program declared for it, which only unsafe code outside its documented contract causes (such as ' +
    'Unsafe.As<T>(o) where (T)o would fail).\n');
}
console.log(JSON.stringify({ target, collectionMode, passed: startupCases.length, failed: 0 }));
