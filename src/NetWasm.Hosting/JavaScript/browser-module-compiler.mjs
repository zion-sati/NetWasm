// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Compiles a program in a browser, and says what a browser that cannot run it lacks.

export class NetWasmUnsupportedBrowserError extends Error {
  constructor(message, options) {
    super(message, options);
    this.name = "NetWasmUnsupportedBrowserError";
  }
}

const requirement = "NetWasm output needs Chrome or Edge 137, Firefox 131 or Safari 18.4, or later.";

// A function that uses the exception-handling (try_table) and SIMD
// instructions NetWasm output uses and the oldest supported browsers added.
const featureProbe = Uint8Array.of(
  0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00,
  0x01, 0x04, 0x01, 0x60, 0x00, 0x00,
  0x03, 0x02, 0x01, 0x00,
  0x0a, 0x1b, 0x01, 0x19, 0x00,
  0x1f, 0x40, 0x00, 0x0b,
  0xfd, 0x0c, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
  0x1a, 0x0b);

// A browser without these features rejects the module with a compile error
// that names an opcode; this names what the browser lacks instead. The error
// says only that the module cannot be compiled, so a browser that lacks several
// of the `features` this app needs is told of them all.
export async function compileModule(bytes, features) {
  if (typeof WebAssembly !== "object" || WebAssembly === null) {
    throw new NetWasmUnsupportedBrowserError(`WebAssembly is unavailable in this browser. ${requirement}`);
  }
  try {
    return await WebAssembly.compile(bytes);
  } catch (error) {
    if (error?.name === "CompileError" && !WebAssembly.validate(featureProbe)) {
      throw new NetWasmUnsupportedBrowserError(
        `This browser does not support WebAssembly exception handling and SIMD. ${requirement}`,
        { cause: error });
    }
    if (error?.name !== "CompileError") throw error;
    const missing = features.filter(({ probe }) => !WebAssembly.validate(Uint8Array.from(probe))).map(({ name }) => name);
    if (missing.length === 0) throw error;
    throw new NetWasmUnsupportedBrowserError(
      `This browser does not support WebAssembly ${missing.join(", or ")}.`, { cause: error });
  }
}
