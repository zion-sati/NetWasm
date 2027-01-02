// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal interface IAppendedDataWriter
{
    // The segments as the module's data section would hold them after its own.
    WasmMergeSink Write(WasmMergeModule module, ImmutableArray<DataSegment> segments);
}
