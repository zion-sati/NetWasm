// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>What an edit wrote into the last compile's module: functions, by index, and static data.</summary>
internal sealed record PatchContent(ImmutableArray<int> Functions, ImmutableArray<DataSegment> Data)
{
    // The build whose running program the patch is for.
    public string From { get; init; } = "";

    // What the running program's runtime learns of the patch's data.
    public ImmutableArray<PatchStartCall> Registrations { get; init; } = [];

    // The stack-trace symbols the running program has under another name or not at all, and the types its names lack; none where
    // it has them all.
    public PatchSymbolNames? Names { get; init; }
}
