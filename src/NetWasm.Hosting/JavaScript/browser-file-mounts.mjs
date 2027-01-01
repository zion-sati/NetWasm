// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files of a browser host that carries the code that mounts into them: one that is a single file, or a component's.

import { createMemoryFileTree } from "./memory-file-tree.mjs";
import { createFileMounting } from "./netwasm.file-mounting.mjs";

// The build writes the options: a function each, or null for a page that has none.
export function createBrowserFileMounts(options) {
  const tree = createMemoryFileTree();
  const { mount, sync } = createFileMounting(tree, options);
  return Object.freeze({ hostFiles: tree.hostFiles, mount, unmount: tree.unmount, sync, list: tree.list, close: tree.close });
}
