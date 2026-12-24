// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class StaticDataWriter : IStaticDataWriter
{
    private const byte ActiveInMemory = 0x00, I32Constant = 0x41, I64Constant = 0x42, End = 0x0b;

    public void Write(DataSegment segment, bool memory64, WasmMergeSink data)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(data);
        data.Byte(ActiveInMemory);
        data.Byte(memory64 ? I64Constant : I32Constant);
        data.Signed((uint)segment.Address);
        data.Byte(End);
        data.Unsigned((uint)segment.Data.Length);
        data.Write(segment.Data.AsSpan());
    }
}
