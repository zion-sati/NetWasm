// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

internal sealed record EditedMethods(
    ImmutableArray<ReachableMethodAnalysis> Methods,
    AnalyzedSites Sites,
    ImmutableArray<EntityKey> Unanalyzed)
{
    // Each method's body before the program's reductions of it, which may have taken what a check looks for.
    public required ImmutableArray<ManagedMethodBody> Written { get; init; }

    // Each edited method's contribution, by name, as a full compile records it.
    public ImmutableDictionary<string, Metadata.Inputs.InputFingerprint> Contributions { get; init; } =
        ImmutableDictionary<string, Metadata.Inputs.InputFingerprint>.Empty;

    // Those the program's reductions rewrote, by name.
    public ImmutableArray<string> Reduced { get; init; } = [];

    // Those that a full compile, with the whole program in view, may give another body, by name.
    public ImmutableArray<string> Undecided { get; init; } = [];
}
