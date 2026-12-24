// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The program's own files, such as its type names, as a directory beside those the app serves. C# only opens and reads them.

const directory = "/netwasm-sidecars";

const openFile = bytes => ({ readViaStream: offset => [[bytes.subarray(Number(offset))], { tag: "ok" }] });

// `files` maps a file's name to its bytes.
export const ownDirectories = files => files.size === 0 ? [] : [[{
  openAt(_pathFlags, path) {
    const bytes = files.get(path);
    if (bytes === undefined) throw Object.assign(new Error(path), { payload: { tag: "no-entry" } });
    return openFile(bytes);
  },
}, directory]];
