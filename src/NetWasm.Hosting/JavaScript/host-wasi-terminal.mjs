// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:cli's terminals for a generated host, whose program has none: Console tells it that its streams are redirected.
export const getNoTerminal = canonical => result => canonical.view().setUint8(canonical.toNumber(result), 0);
