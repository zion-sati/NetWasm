// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// What a block adds, as the walk finds it.
internal sealed class ValueBlockParts
{
    internal List<ValueEdge> Edges { get; } = [];
    internal List<ValueCall> Calls { get; } = [];
    internal List<ValueField> Fields { get; } = [];
    internal List<CliTypeIdentity> Constructed { get; } = [];
    internal List<CliTypeIdentity> StaticTypes { get; } = [];
    // What the conditional branch it ends with tests, and where that takes it.
    internal ComparedValue? Tested { get; set; }
    internal ValueBranch? Branch { get; set; }
    // The stack it leaves; null for a block nothing reaches.
    internal ValueSlot[]? Left { get; set; }

    internal ValueBlock Build() => new([.. Edges], [.. Calls], [.. Fields], [.. Constructed], [.. StaticTypes], Branch);
}
