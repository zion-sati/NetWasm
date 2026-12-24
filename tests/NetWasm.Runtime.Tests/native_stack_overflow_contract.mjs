// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Native code that overflows its stack traps and leaves the program's data as it was. The stack is at the start of
// memory: above the data, an overflow would overwrite the data and go on.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createRuntimeContractImports } from './runtime-contract-imports.mjs';

const [modulePath, target] = process.argv.slice(2);
if (!modulePath || !target) throw new Error('usage: native_stack_overflow_contract.mjs <module> <target>');
const policy = JSON.parse(await readFile(
  new URL('../../src/NetWasm.Runtime.Pack/runtime/runtime-policy.json', import.meta.url), 'utf8'));
const dataSize = 65536;
const dataValue = 0xA5;
const stackFrames = policy.nativeStackSizeBytes / 1024;
const module = await WebAssembly.compile(await readFile(modulePath));

async function useStack(frames) {
  const instance = await WebAssembly.instantiate(module,
    createRuntimeContractImports(target, () => instance.exports.memory));
  const { memory, native_stack_probe_fill: fill, native_stack_probe_use: use } = instance.exports;
  const data = Number(fill());
  const changed = () => new Uint8Array(memory.buffer, data, dataSize).reduce((sum, value) => sum + (value !== dataValue), 0);
  assert.equal(changed(), 0);
  let trap = null;
  try {
    use(frames);
  } catch (error) {
    trap = error;
  }
  return { changed: changed(), trap };
}

// A frame takes its 1 KiB array, and in a debug build a little more: a release build fits exactly stackFrames of them.
assert.deepEqual(await useStack(stackFrames - 8), { changed: 0, trap: null });
for (const frames of [stackFrames + 1, 2 * stackFrames, 4 * stackFrames]) {
  const { changed, trap } = await useStack(frames);
  assert.ok(trap instanceof WebAssembly.RuntimeError, `${frames} KiB of frames did not trap`);
  assert.match(trap.message, /out of bounds/);
  assert.equal(changed, 0, `${frames} KiB of frames changed ${changed} bytes of the program's data`);
}
