// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files of a generated page, worker or command host, which loads netwasm.file-mounting.mjs when something is first
// mounted. `load` imports it, given how many times that
// has failed. `unmount` needs nothing of it: it takes away what has been mounted, at once.

import { createMemoryFileTree } from "./memory-file-tree.mjs";

export function createLoadedFileMounts(options, load) {
  const tree = createMemoryFileTree();
  let mounting = null;
  let failures = 0;

  // Calls that come while it loads wait for the same load, and go on in their order.
  const loaded = () => mounting ??= load(failures)
    .then(({ createFileMounting }) => createFileMounting(tree, options))
    .catch(error => {
      // The network may be back at the next call, or the site's files complete again after a deployment.
      mounting = null;
      failures++;
      throw error;
    });

  return Object.freeze({
    hostFiles: tree.hostFiles,
    mount: async (guestPath, source, mountOptions) => (await loaded()).mount(guestPath, source, mountOptions),
    unmount: tree.unmount,
    close: tree.close,
    sync: async guestPath => (await loaded()).sync(guestPath),
    list: tree.list,
  });
}
