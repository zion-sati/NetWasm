// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The app's own wasi:random/random, which it declares as HostSupplied: open() gets it. A case replaces `random`.
const realBytes = count => crypto.getRandomValues(new Uint8Array(count));
const getRandomBytes = count => (globalThis.behaviorState?.random ?? realBytes)(Number(count));

export const modules = {
  // The chunks a case gives. Without any the input has ended.
  "wasi:cli/stdin": { readViaStream: () => [globalThis.behaviorState?.input ?? [], { tag: "ok" }] },
  "wasi:random/random": {
    getRandomBytes,
    getRandomU64: () => new DataView(getRandomBytes(8n).buffer).getBigUint64(0),
  },
};
