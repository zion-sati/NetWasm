// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The names a program's exception types have in its host's reports: a JSON object, by runtime type ID. A build writes it
// for a program that does not read its own names, whose host then needs no reader of the type-symbols sidecar.
export function readTypeNames(bytes) {
  const types = new Map(Object.entries(JSON.parse(new TextDecoder().decode(bytes))).map(([id, displayName]) => {
    if (typeof displayName !== "string") throw new TypeError(`the name of type ${id} must be a string`);
    return [Number(id), { displayName }];
  }));
  return Object.freeze({ types });
}
