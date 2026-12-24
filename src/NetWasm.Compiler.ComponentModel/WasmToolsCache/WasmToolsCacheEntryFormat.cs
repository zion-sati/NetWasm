// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal static class WasmToolsCacheEntryFormat
{
    // The first four bytes of every entry file.
    public const uint Magic = 0x4357544E;
}
