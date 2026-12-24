// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// A hit marks its entry as used.
internal sealed class WasmToolsCacheLookup(
    IWasmToolsCacheEntryReader reader,
    IWasmToolsCacheOutputRestorer restorer,
    IWasmToolsCacheUseMarker marker) : IWasmToolsCacheLookup
{
    private readonly IWasmToolsCacheEntryReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IWasmToolsCacheOutputRestorer _restorer = restorer ?? throw new ArgumentNullException(nameof(restorer));
    private readonly IWasmToolsCacheUseMarker _marker = marker ?? throw new ArgumentNullException(nameof(marker));

    public ToolResult? Find(WasmToolsCacheKey key)
    {
        if (_reader.Read(key.EntryPath) is { } entry &&
            (key.OutputPath is null) == (entry.Output is null) &&
            _restorer.Restore(key.OutputPath, entry.Output))
        {
            _marker.Mark(key.EntryPath);
            return entry.Result;
        }
        return null;
    }
}
