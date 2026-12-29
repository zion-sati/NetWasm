// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class AppendedDataWriter(IStaticDataWriter data) : IAppendedDataWriter
{
    private readonly IStaticDataWriter _data = data ?? throw new ArgumentNullException(nameof(data));

    public WasmMergeSink Write(WasmMergeModule module, ImmutableArray<DataSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (module.HasDataCount)
            throw WasmMergeRead.Invalid("a hot-reload build needs a module that counts no data segments");
        var memory64 = SingleMemory.Of(module).Is64;
        var written = new WasmMergeSink();
        foreach (var segment in segments) _data.Write(segment, memory64, written);
        return written;
    }
}
