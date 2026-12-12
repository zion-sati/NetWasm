// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Test fixture, not packed (*.test.mjs). Asset format 2: each zone is an entry whose file is the given number of bytes; zone.tab is an entry too.
export function timeZoneContainer(zones, version = "2026c") {
  const parts = [Uint8Array.of(0x4e, 0x57, 0x54, 0x5a, 2, 0, 0, 0)];
  const text = value => {
    const bytes = new TextEncoder().encode(value);
    const header = new Uint8Array(2);
    new DataView(header.buffer).setUint16(0, bytes.length, true);
    parts.push(header, bytes);
  };
  const int32 = value => {
    const bytes = new Uint8Array(4);
    new DataView(bytes.buffer).setInt32(0, value, true);
    parts.push(bytes);
  };
  text(version);
  int32(zones.length);
  for (const [name, length] of zones) {
    text(name);
    int32(length);
    parts.push(new Uint8Array(length));
  }
  parts.push(new Uint8Array(32));
  const result = new Uint8Array(parts.reduce((length, part) => length + part.length, 0));
  let offset = 0;
  for (const part of parts) {
    result.set(part, offset);
    offset += part.length;
  }
  return result;
}
