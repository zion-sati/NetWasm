// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT


// The web actions every browser host takes. Each looks its browser API up when
// it runs, so a page whose browser lacks one still imports, and the failure
// surfaces from open() or run(), where the application can report it.
export const webPlatform = Object.freeze({
  compileCoreModule,
  createModuleUrl: bytes => URL.createObjectURL(new Blob([bytes], { type: "text/javascript" })),
  digest,
  fetch: (input, init) => globalThis.fetch(input, init),
  importModule: url => import(url),
  revokeModuleUrl: url => URL.revokeObjectURL(url),
});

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

// A function that uses i8x16.relaxed_swizzle. Only an app built with
// NetWasmRelaxedSimd needs relaxed SIMD.
const relaxedSimdProbe = Uint8Array.of(
  0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00,
  0x01, 0x05, 0x01, 0x60, 0x00, 0x01, 0x7b,
  0x03, 0x02, 0x01, 0x00,
  0x0a, 0x0f, 0x01, 0x0d, 0x00,
  0x41, 0x00, 0xfd, 0x0f, 0x41, 0x00, 0xfd, 0x0f,
  0xfd, 0x80, 0x02, 0x0b);

// A memory with 64-bit addresses, which only a wasm64 app needs.
const memory64Probe = Uint8Array.of(
  0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00,
  0x05, 0x03, 0x01, 0x04, 0x00);

// The module says only that it cannot be compiled, so a browser that lacks both features is told of both.
const optionalFeatures = [
  [relaxedSimdProbe, "relaxed SIMD, which an app built with NetWasmRelaxedSimd needs"],
  [memory64Probe, "64-bit memory, which a wasm64 app needs"],
];

// A browser without these features rejects the module with a compile error
// that names an opcode; this names what the browser lacks instead.
async function compileCoreModule(bytes) {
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
    const missing = optionalFeatures.filter(([probe]) => !WebAssembly.validate(probe)).map(([, feature]) => feature);
    if (missing.length === 0) throw error;
    throw new NetWasmUnsupportedBrowserError(
      `This browser does not support WebAssembly ${missing.join(", or ")}.`, { cause: error });
  }
}

// Browsers provide crypto.subtle only in a secure context, a page served over
// HTTPS or from localhost, so a page served over plain HTTP, such as a
// development build opened from a phone on the local network, hashes in
// JavaScript. That code loads only on such a page, the first time it hashes.
async function digest(algorithm, data) {
  if (algorithm !== "SHA-256") throw new TypeError(`unsupported digest algorithm '${algorithm}'`);
  const subtle = globalThis.crypto?.subtle;
  return subtle === undefined ? (await import("./sha256.mjs")).sha256(data) : subtle.digest(algorithm, data);
}
