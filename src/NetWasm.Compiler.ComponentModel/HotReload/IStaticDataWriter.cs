// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal interface IStaticDataWriter
{
    // Writes an active segment of memory 0, as the data section holds it. A 64-bit memory takes its address as an i64.
    void Write(DataSegment segment, bool memory64, WasmMergeSink data);
}
