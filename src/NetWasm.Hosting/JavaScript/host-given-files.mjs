// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An app's files as the caller's own function gives them, for a host that fetches nothing.

import { indexHostFiles, isOptionalHostFile } from "./host-files.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { objectKind } from "./object-kind.mjs";

// All files are asked for at once. Without `readFile` an app runs only if every file is optional.
export async function readGivenFiles(files, readFile) {
  if (readFile === undefined) {
    assertAllOptional(files);
    return indexHostFiles([]);
  }
  if (typeof readFile !== "function") throw new TypeError("createHost() option 'readFile' must be a function");
  return indexHostFiles(await Promise.all(files.map(file => readGivenFile(file, readFile))));
}

function assertAllOptional(files) {
  const required = files.filter(file => !isOptionalHostFile(file)).map(file => file.name);
  if (required.length !== 0) throw new TypeError(`createHost() needs the option 'readFile', for ${required.join(", ")}`);
}

async function readGivenFile(file, readFile) {
  let value;
  try {
    value = await readFile(file);
  } catch (cause) {
    if (isOptionalHostFile(file)) return null;
    throw new NetWasmHostError(`readFile() failed for ${file.name}`, { cause });
  }
  if (value === undefined) {
    if (isOptionalHostFile(file)) return null;
    throw new NetWasmHostError(`readFile() returned nothing for ${file.name}, which the app needs`);
  }
  return { file, bytes: asBytes(value, file.name) };
}

function asBytes(value, name) {
  const kind = objectKind(value);
  if (kind === "Uint8Array") return value;
  if (kind === "ArrayBuffer") return new Uint8Array(value);
  throw new TypeError(`readFile() must return a Uint8Array or an ArrayBuffer for ${name}`);
}
