// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmLinearMemoryReader : IWasmLinearMemoryReader
{
    private const byte MemoryKind = 2;
    private const uint Shared = 0x02;
    private const uint Is64 = 0x04;
    private const int BytesPerPageShift = 16;

    public WasmLinearMemory? Read(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        WasmMergeRange[] memories =
        [
            .. parsed.Imports.Where(static import => import.Kind == MemoryKind).Select(static import => import.Descriptor),
            .. parsed.Memories,
        ];
        if (memories is not [var memory]) return null;
        var at = memory.Start;
        var flags = WasmMergeRead.Unsigned(coreModule, ref at);
        return new((flags & Is64) != 0, (flags & Shared) != 0, (ulong)WasmMergeRead.Unsigned(coreModule, ref at) << BytesPerPageShift);
    }
}
