// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal interface IWasmToolsCacheLookup
{
    // The kept result of the command, its output file back in place, or null when it is not kept.
    ToolResult? Find(WasmToolsCacheKey key);
}
