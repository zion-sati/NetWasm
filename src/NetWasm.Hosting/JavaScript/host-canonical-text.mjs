// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Strings the program passes to a generated host through the canonical ABI.

const text = new TextDecoder();

export const readText = (canonical, address, length) => text.decode(canonical.bytes(address, length));

// The string whose address and length are stored at `address`.
export const readStoredText = (canonical, address) =>
  readText(canonical, canonical.readPointer(address), canonical.readPointer(address + canonical.pointerSize));
