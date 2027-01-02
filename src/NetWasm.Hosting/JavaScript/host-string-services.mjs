// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { bufferView } from "./guest-memory-view.mjs";
import { codeUnitsAreNative } from "./guest-string-reader.mjs";
import { guestUnsigned } from "./guest-unsigned.mjs";
import { interopHandles } from "./host-interop-handles.mjs";

// How managed code takes a string JavaScript gave it, by handle: its length, then its UTF-16 code units, then the
// handle's release. The program answers for a handle that is no string, so nothing here throws. Each function takes the
// running instance and gives the one the program imports.

const read = (host, handle) => {
  try { return interopHandles(host).get(handle); } catch { return undefined; }
};

export const stringLength = host => handle => {
  const value = read(host, handle);
  return typeof value === "string" ? value.length : -1;
};

export const copyString = host => (handle, destination) => {
  const value = read(host, handle);
  const { buffer } = host.memory;
  const address = guestUnsigned(destination);
  const data = address + host.stringDataOffset;
  if (typeof value !== "string" || !(address > 0) || data + value.length * 2 > buffer.byteLength
      || bufferView(buffer).getInt32(address + host.stringLengthOffset, true) !== value.length) {
    return 1;
  }
  if (codeUnitsAreNative && data % 2 === 0) {
    const units = new Uint16Array(buffer, data, value.length);
    for (let index = 0; index < value.length; index++) units[index] = value.charCodeAt(index);
  } else {
    const view = bufferView(buffer);
    for (let index = 0; index < value.length; index++) view.setUint16(data + index * 2, value.charCodeAt(index), true);
  }
  return 0;
};

export const releaseInteropHandle = host => handle => {
  try { interopHandles(host).release(handle); } catch { }
};
