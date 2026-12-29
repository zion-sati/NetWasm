// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files of a program that reads or writes them: a file system in memory, which JavaScript mounts files into, beside
// the program's own files. It answers at once, so no call of the program waits. The functions of the program's imports
// are in host-wasi-file-paths.mjs, host-wasi-file-changes.mjs and host-wasi-file-streams.mjs, and a program loads those it
// calls.

import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { writeOutcome } from "./host-wasi-file-types.mjs";
import { createFileView } from "./wasi-filesystem.mjs";

const programDirectory = "/netwasm-sidecars";
// The state of an async call that has already returned.
const returned = 2;

// `files` are the program's own, by name, and `hostFiles` the file system in memory.
export function createFileSystem(host, canonical, { files, hostFiles }) {
  const { actions, filesystem: system } = createFileView({
    grants: [{ guestPath: "/", hostPath: "/", readOnly: false, root: "/" }],
    hostFiles,
    // Windows' special names are plain ones in memory, where a path with a backslash is refused.
    refusesNames: () => false,
  }, {});
  for (const [name, bytes] of files) system.mountReadOnlyFile({ guestPath: `${programDirectory}/${name}`, bytes });
  host.closing.push(system.dispose);
  // What the program holds by number: descriptors, streams and futures.
  const handles = createInteropHandleTable();
  const answer = (result, outcome, offset, writeValue) => {
    writeOutcome(canonical, canonical.toNumber(result), outcome, offset, writeValue);
    return returned;
  };
  return Object.freeze({
    canonical,
    handles,
    getDirectories: system.preopens.getDirectories,
    // Calls a descriptor's method and writes its outcome, whose value `writeValue` writes `offset` bytes in.
    run: (result, descriptor, method, given, offset, writeValue) =>
      answer(result, handles.get(descriptor)[method](...given), offset, writeValue),
    // The same for an operation of wasi-file-operations.mjs.
    runOperation: (result, descriptor, operation, given, offset, writeValue) =>
      answer(result, operation(actions, handles.get(descriptor), ...given), offset, writeValue),
  });
}
