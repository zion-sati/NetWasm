// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal interface IWasmToolsCacheEntryWriter
{
    // Whether the entry was kept; the cache only saves time, so a file that cannot be written is not a failure.
    bool Write(string path, ToolResult result, string? outputPath);
}
