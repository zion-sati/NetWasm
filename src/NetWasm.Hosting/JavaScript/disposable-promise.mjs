// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

const disposeKeys = [Symbol.dispose, Symbol.for("dispose")].filter(key => typeof key === "symbol");

// A host call's promise that its caller can dispose, as one does when the guest cancels the call.
export function disposable(promise, dispose) {
  for (const key of disposeKeys) promise[key] = dispose;
  return promise;
}
