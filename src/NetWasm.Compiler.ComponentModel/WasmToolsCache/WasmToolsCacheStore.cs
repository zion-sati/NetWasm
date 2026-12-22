// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// Only successes are kept, and a new entry that takes the directory past its capacity trims it.
internal sealed class WasmToolsCacheStore(
    IWasmToolsCacheEntryWriter writer,
    IWasmToolsCacheTrimmer trimmer) : IWasmToolsCacheStore
{
    private readonly IWasmToolsCacheEntryWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IWasmToolsCacheTrimmer _trimmer = trimmer ?? throw new ArgumentNullException(nameof(trimmer));

    public void Store(WasmToolsCacheKey key, ToolResult result)
    {
        if (result.ExitCode == 0 && _writer.Write(key.EntryPath, result, key.OutputPath))
        {
            _trimmer.Trim();
        }
    }
}
