// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { bufferView } from "./guest-memory-view.mjs";
import { codeUnitsAreNative } from "./guest-string-reader.mjs";
import { guestUnsigned } from "./guest-unsigned.mjs";

// How managed code takes a string JavaScript gave it, by handle: its length, then its UTF-16 code units, then the
// handle's release. The program answers for a handle that is no string, so nothing here throws.
export function createStringServices(host, stringLengthOffset, stringDataOffset) {
  const read = handle => {
    try { return host.handles.get(handle); } catch { return undefined; }
  };
  return {
    interop_string_length(handle) {
      const value = read(handle);
      return typeof value === "string" ? value.length : -1;
    },
    interop_copy_string_utf16(handle, destination) {
      const value = read(handle);
      const { buffer } = host.memory;
      const address = guestUnsigned(destination);
      const data = address + stringDataOffset;
      if (typeof value !== "string" || !(address > 0) || data + value.length * 2 > buffer.byteLength
          || bufferView(buffer).getInt32(address + stringLengthOffset, true) !== value.length) {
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
    },
    interop_release_handle(handle) {
      try { host.handles.release(handle); } catch { }
    },
  };
}
