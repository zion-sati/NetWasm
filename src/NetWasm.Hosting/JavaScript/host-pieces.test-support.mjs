// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A split program for the tests of the generated hosts: a main module and a piece, as the build writes them.

const encoder = new TextEncoder();
const name = text => [encoder.encode(text).length, ...encoder.encode(text)];
const section = (id, contents) => [id, contents.length, ...contents];
const header = [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00];
const typeSection = section(1, [1, 0x60, 0, 1, 0x7f]); // () -> i32
const body = value => [4, 0, 0x41, value, 0x0b]; // i32.const value
const build = id => id === undefined ? [] : section(0, [...name("netwasm.build"), ...encoder.encode(id)]);

// A split table of two slots and a function, exported as the pieces need them.
export const mainModule = id => new WebAssembly.Module(new Uint8Array([
  ...header,
  ...typeSection,
  ...section(3, [1, 0]),
  ...section(4, [1, 0x70, 0x00, 2]),
  ...section(7, [2, ...name("netwasm.split.table"), 1, 0, ...name("netwasm.split.f0"), 0, 0]),
  ...section(10, [1, ...body(7)]),
  ...build(id),
]));

// Imports the main module's table and function, and fills slot 1 with its own function, which returns 42.
export const pieceModule = id => new WebAssembly.Module(new Uint8Array([
  ...header,
  ...typeSection,
  ...section(2, [2,
    ...name("netwasm.split.main"), ...name("table"), 1, 0x70, 0x00, 2,
    ...name("netwasm.split.main"), ...name("f0"), 0, 0]),
  ...section(3, [1, 0]),
  ...section(9, [1, 0x00, 0x41, 1, 0x0b, 1, 1]),
  ...section(10, [1, ...body(42)]),
  ...build(id),
]));

export const pieceFile = piece => Object.freeze({ name: `App.${piece}.lazy.wasm`, kind: "lazy-piece", size: 1, sha256: "" });
