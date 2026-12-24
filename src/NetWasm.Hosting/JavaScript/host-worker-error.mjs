// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a page's call to a worker fails with.
export class NetWasmWorkerError extends Error {
  // The rest is what the worker described: see host-worker-error-description.mjs. A session that fails on the page's side
  // has none of it.
  constructor(message, { category = "hostFailure", detail = null, exitCode = null, managed = null, operation = null, remoteStack = null } = {}) {
    super(message);
    this.name = "NetWasmWorkerError";
    this.category = category;
    this.detail = detail;
    this.exitCode = exitCode;
    this.managed = managed;
    this.operation = operation;
    this.remoteStack = remoteStack;
  }
}

// A task the program canceled rejects with an AbortError, as on the page.
export function readWorkerError({ message, ...description }) {
  return description.category === "cancelled"
    ? new DOMException(message, "AbortError")
    : new NetWasmWorkerError(message, description);
}
