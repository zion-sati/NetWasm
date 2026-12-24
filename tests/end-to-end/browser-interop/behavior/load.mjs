// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// open() on a custom host: the loader a user would write, for a module and files that `read` gives by name.
export function createOpener({ createHost, files }, moduleName, read) {
  const compile = async name => WebAssembly.compile(await read(name));
  const isPiece = file => file.kind === "lazy-piece";
  const given = {
    ...files.some(file => !isPiece(file)) && { readFile: file => read(file.name) },
    ...files.some(isPiece) && { loadPiece: piece => compile(piece.name) },
  };
  return async options => createHost(await compile(moduleName), { ...given, ...options });
}
