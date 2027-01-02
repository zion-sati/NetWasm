// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { assertPlainDataObject } from "./plain-data-object.mjs";

const optionNames = new Set(["environment", "modules", "onNotification", "stderr", "stdout"]);

// The options a program passed to open(), checked.
export function readOpenOptions(value) {
  if (value === undefined) return Object.freeze({});
  readHandlerOptions(value, optionNames, "open() options");
  return value;
}

// Checks that options have no other names than `names`, and functions for what the program sends. `label` names them.
export function readHandlerOptions(value, names, label) {
  assertPlainDataObject(value, label);
  for (const name of Object.keys(value)) {
    if (!names.has(name)) throw new TypeError(`${label}: '${name}' is unsupported`);
  }
  for (const name of ["onNotification", "stderr", "stdout"]) {
    if (value[name] !== undefined && typeof value[name] !== "function") {
      throw new TypeError(`${label}: ${name} must be a function`);
    }
  }
}
