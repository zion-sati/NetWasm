// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// What a part of a block adds, as the walk finds it.
internal sealed class ValuePartFacts
{
    internal List<ValueEdge> Edges { get; } = [];
    internal List<ValueCall> Calls { get; } = [];
    internal List<ValueField> Fields { get; } = [];
    internal List<CliTypeIdentity> Constructed { get; } = [];
    internal List<CliTypeIdentity> StaticTypes { get; } = [];
    // What ends the part before the block does.
    internal ValueEnding? Ending { get; set; }

    internal ValueBlockPart Build() => new([.. Edges], [.. Calls], [.. Fields], [.. Constructed], [.. StaticTypes], Ending);
}
