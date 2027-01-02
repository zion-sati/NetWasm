// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Gives a raw module its symbols files, which its host has read before the program starts. Only the generated module of a
// program that reads one imports this.

import { typeSymbolsKind } from "./symbol-sidecar-reader.mjs";

// The length of the program's file of a kind, or -1 without one. Copies it to an address other than zero, where the program
// has made room for all of it.
export const readSymbols = host => (kind, address) => {
  const { typeNames, stackTraceNames } = host.symbolFiles;
  const file = kind === typeSymbolsKind ? typeNames : stackTraceNames;
  // The host of a program that takes edits has read its type names already, and keeps the file with them.
  const bytes = file?.bytes ?? file;
  if (bytes === undefined) return -1;
  // A 32-bit address comes signed, a 64-bit one as a BigInt.
  const start = typeof address === "bigint" ? Number(address) : address >>> 0;
  if (start !== 0) new Uint8Array(host.memory.buffer, start, bytes.length).set(bytes);
  return bytes.length;
};
