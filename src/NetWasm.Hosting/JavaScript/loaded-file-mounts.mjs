// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files of a generated page, worker or command host, which loads netwasm.file-mounting.mjs when something is first
// mounted. `load` imports it. `unmount` needs nothing of it: it takes away what has been mounted, at once.

import { createMemoryFileTree } from "./memory-file-tree.mjs";

export function createLoadedFileMounts(options, load) {
  const tree = createMemoryFileTree();
  let mounting = null;

  // Calls that come while it loads wait for the same load, and go on in their order.
  const loaded = () => mounting ??= load().then(
    ({ createFileMounting }) => createFileMounting(tree, options),
    error => {
      // The network may be back at the next call.
      mounting = null;
      throw error;
    });

  return Object.freeze({
    hostFiles: tree.hostFiles,
    mount: async (guestPath, source, mountOptions) => (await loaded()).mount(guestPath, source, mountOptions),
    unmount: tree.unmount,
    sync: async guestPath => (await loaded()).sync(guestPath),
    list: tree.list,
  });
}
