// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Root frames in a linked runtime, where a reference has the target's own size: frame_arena_contract.c runs on the build
// machine, whose references of eight bytes never let a count of slots overflow.
// Usage: node root_frame_contract.mjs <module> <target>
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createRuntimeContractImports } from './runtime-contract-imports.mjs';

const [modulePath, target] = process.argv.slice(2);
assert.ok(target === 'wasm32' || target === 'wasm64');
const referenceSize = target === 'wasm64' ? 8 : 4;
const address = value => target === 'wasm64' ? BigInt(value) : value;
let api;
({ exports: api } = await WebAssembly.instantiate(await WebAssembly.compile(await readFile(modulePath)),
  createRuntimeContractImports(target, () => api.memory)));
api.initialize(address(65536 * 2), 1);

const enter = slots => Number(api.root_frame_enter(slots)) >>> 0;
const leave = frame => api.root_frame_leave(address(frame));
const traps = (action, message) => assert.throws(action, WebAssembly.RuntimeError, message);
// Counts whose bytes do not fit an address of four bytes. The bytes of the first two wrap around to none and to one slot.
const unaddressable = target === 'wasm32' ? [0x40000000, 0x40000001, 0xffffffff] : [];
const refuseUnaddressable = when => {
  for (const slots of unaddressable) traps(() => api.root_frame_enter(slots), `${slots} slots ${when} must trap`);
};

refuseUnaddressable('as the first frame');
const outer = enter(2);
const inner = enter(3);
assert.equal(inner, outer + 2 * referenceSize);
const top = inner + 3 * referenceSize;
refuseUnaddressable('above other frames');
for (let offset = 1; offset < referenceSize; offset++) {
  traps(() => leave(outer + offset), `a frame ${offset} bytes past a slot must trap`);
  traps(() => leave(inner + offset), `a frame ${offset} bytes past a slot must trap`);
}
traps(() => leave(top + referenceSize), 'a frame above the last one must trap');
traps(() => leave(outer - referenceSize), 'a frame below the first one must trap');
// What trapped changed nothing: the next frame starts where the last one ends.
assert.equal(enter(1), top);
leave(top);
leave(inner);
leave(outer);
assert.equal(enter(1), outer);
leave(outer);
console.log(JSON.stringify({ target, unaddressable: unaddressable.length * 2, unaligned: (referenceSize - 1) * 2 }));
