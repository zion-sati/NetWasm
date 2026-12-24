// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How the canonical ABI lays out what wasi:http/types passes in the program's memory. P is the pointer size.

import { readText } from "./host-canonical-text.mjs";

const ok = 0;
const failed = 1;
const present = 1;
// Where the payload of a result with an error-code starts, and then an error-code's own: both hold a u64.
const outcomeOffset = 8;
const errorOffset = 8;

// The cases of each variant, in the order the interface declares them.
export const methods = Object.freeze(["get", "head", "post", "put", "delete", "connect", "options", "trace", "patch", "other"]);
export const schemes = Object.freeze(["HTTP", "HTTPS", "other"]);
const headerErrors = Object.freeze(["invalid-syntax", "forbidden"]);
// Those a host that sends through fetch reports.
const errorCodes = Object.freeze({
  "connection-timeout": 8, "connection-read-timeout": 9, "HTTP-request-URI-invalid": 19, "HTTP-response-incomplete": 25,
  "internal-error": 38,
});

// A result<fields, header-error>. `outcome` holds the handle of the fields.
export function writeFieldsOutcome(canonical, address, outcome) {
  const view = canonical.view();
  const payload = address + canonical.pointerSize;
  view.setUint8(address, outcome.tag === "ok" ? ok : failed);
  if (outcome.tag === "ok") view.setInt32(payload, outcome.val, true);
  else view.setUint8(payload, headerErrors.indexOf(outcome.val));
}

// A result with an error-code. `writeValue` writes the value of one that has any.
export function writeOutcome(canonical, address, outcome, writeValue = () => {}) {
  const succeeded = outcome.tag === "ok";
  canonical.view().setUint8(address, succeeded ? ok : failed);
  const payload = address + outcomeOffset;
  if (succeeded) writeValue(payload, outcome.val);
  else writeErrorCode(canonical, payload, outcome.val);
}

function writeErrorCode(canonical, address, { tag, val }) {
  const view = canonical.view();
  view.setUint8(address, errorCodes[tag]);
  // An internal-error may have a text.
  view.setUint8(address + errorOffset, val === undefined ? 0 : present);
  if (val !== undefined) canonical.writeString(address + errorOffset + canonical.pointerSize, val);
}

// A result<option<fields>, error-code>. fetch reports no trailers, so one that succeeded has no fields.
export const writeTrailers = (canonical, address, outcome) =>
  writeOutcome(canonical, address, outcome, payload => canonical.view().setUint8(payload, 0));

// The result<option<fields>, error-code> the program gives a request, as whether it succeeded and the handle of its fields.
export function readTrailers(canonical, address) {
  const view = canonical.view();
  const payload = address + outcomeOffset;
  const succeeded = view.getUint8(address) === ok;
  return { succeeded, fields: succeeded && view.getUint8(payload) === present ? view.getInt32(payload + 4, true) : undefined };
}

// A list<tuple<string, list<u8>>>: the names and values of fields.
export function readEntries(canonical, address, count) {
  const size = canonical.pointerSize;
  return Array.from({ length: count }, (_, index) => {
    const [name, nameLength, value, valueLength] =
      [0, 1, 2, 3].map(field => canonical.readPointer(address + (index * 4 + field) * size));
    return [readText(canonical, name, nameLength), canonical.bytes(value, valueLength).slice()];
  });
}

export const writeEntries = (canonical, address, entries) =>
  canonical.writeList(address, entries, canonical.pointerSize * 4, (target, [name, value]) => {
    canonical.writeString(target, name);
    canonical.writeBytes(target + canonical.pointerSize * 2, value);
  });
