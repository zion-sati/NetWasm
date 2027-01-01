// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { memory64, relaxedSimd } from "./browser-features.mjs";
import { compileModule } from "./browser-module-compiler.mjs";

// The web actions every browser host takes. Each looks its browser API up when
// it runs, so a page whose browser lacks one still imports, and the failure
// surfaces from open() or run(), where the application can report it.
// The hosts written for one program take the functions they use instead, and
// name the features their program needs.
export const webPlatform = Object.freeze({
  compileCoreModule: bytes => compileModule(bytes, [relaxedSimd, memory64]),
  createModuleUrl: bytes => URL.createObjectURL(new Blob([bytes], { type: "text/javascript" })),
  digest,
  fetch: (input, init) => globalThis.fetch(input, init),
  importModule: url => import(url),
  revokeModuleUrl: url => URL.revokeObjectURL(url),
});

// Browsers provide crypto.subtle only in a secure context, a page served over
// HTTPS or from localhost, so a page served over plain HTTP, such as a
// development build opened from a phone on the local network, hashes in
// JavaScript. That code loads only on such a page, the first time it hashes.
async function digest(algorithm, data) {
  if (algorithm !== "SHA-256") throw new TypeError(`unsupported digest algorithm '${algorithm}'`);
  const subtle = globalThis.crypto?.subtle;
  return subtle === undefined ? (await import("./sha256.mjs")).sha256(data) : subtle.digest(algorithm, data);
}
