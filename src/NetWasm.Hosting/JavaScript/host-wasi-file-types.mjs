// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How the canonical ABI lays out what wasi:filesystem/types passes in the program's memory. P is the pointer size.

const ok = 0;
const failed = 1;
const timestampGiven = 2;

// The cases of each variant, in the order the interface declares them.
export const errorCodes = Object.freeze([
  "access", "already", "bad-descriptor", "busy", "deadlock", "quota", "exist", "file-too-large", "illegal-byte-sequence",
  "in-progress", "interrupted", "invalid", "io", "is-directory", "loop", "too-many-links", "message-size", "name-too-long",
  "no-device", "no-entry", "no-lock", "insufficient-memory", "insufficient-space", "not-directory", "not-empty",
  "not-recoverable", "unsupported", "no-tty", "no-such-device", "overflow", "not-permitted", "pipe", "read-only",
  "invalid-seek", "text-file-busy", "cross-device", "other",
]);
const fileTypes = Object.freeze([
  "block-device", "character-device", "directory", "fifo", "symbolic-link", "regular-file", "socket", "other",
]);
const timestampChanges = Object.freeze(["no-change", "now", "timestamp"]);

// The members of each flags type, from its lowest bit.
export const pathFlags = Object.freeze(["symlinkFollow"]);
export const openFlags = Object.freeze(["create", "directory", "exclusive", "truncate"]);
export const descriptorFlags = Object.freeze([
  "read", "write", "fileIntegritySync", "dataIntegritySync", "requestedWriteSync", "mutateDirectory",
]);

export const readFlags = (names, bits) => Object.fromEntries(names.map((name, bit) => [name, (bits >> bit & 1) !== 0]));

// A new-timestamp.
export function readTimestampChange(view, address) {
  const tag = view.getUint8(address);
  return tag === timestampGiven
    ? { tag: timestampChanges[tag], val: { seconds: view.getBigInt64(address + 8, true), nanoseconds: view.getUint32(address + 16, true) } }
    : { tag: timestampChanges[tag] };
}

// A result with an error-code. Its payload starts at `offset`, and `writeValue` writes the value of one that has any.
export function writeOutcome(canonical, address, outcome, offset, writeValue = () => {}) {
  const succeeded = outcome.tag === "ok";
  const view = canonical.view();
  view.setUint8(address, succeeded ? ok : failed);
  if (succeeded) writeValue(address + offset, outcome.val);
  else view.setUint8(address + offset, errorCodes.indexOf(outcome.val.tag));
}

export const fileTypeSize = pointerSize => pointerSize * 4;

// A descriptor-type. No text goes with "other".
export function writeFileType(canonical, address, { tag }) {
  const view = canonical.view();
  view.setUint8(address, fileTypes.indexOf(tag));
  view.setUint8(address + canonical.pointerSize, 0);
}

// A descriptor-stat: its type, link count and size, then three times that may be absent.
export const writeStatus = canonical => (address, status) => {
  writeFileType(canonical, address, status.type);
  const view = canonical.view();
  const fields = address + fileTypeSize(canonical.pointerSize);
  view.setBigUint64(fields, status.linkCount, true);
  view.setBigUint64(fields + 8, status.size, true);
  [status.dataAccessTimestamp, status.dataModificationTimestamp, status.statusChangeTimestamp].forEach((time, index) => {
    const option = fields + 16 + index * 24;
    view.setUint8(option, time === undefined ? 0 : 1);
    if (time === undefined) return;
    view.setBigInt64(option + 8, time.seconds, true);
    view.setUint32(option + 16, time.nanoseconds, true);
  });
};
