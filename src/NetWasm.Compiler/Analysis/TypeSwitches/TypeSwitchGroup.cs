// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// One comparison with typeof(X) in an analyzed body: what its typeof and the code its equal edge guards add to the
// program, which the closure applies once X's Type object can exist and the group it lies in (Parent, -1 for none) is
// applied. Regions: the exception regions whose handlers that code holds.
internal sealed record TypeSwitchGroup(
    TypeComparisonSite Site,
    int Parent,
    ReachabilityInstructionAnalysis Instructions,
    ImmutableArray<ReachabilityExceptionRequirement> Exceptions,
    ImmutableArray<CilExceptionRegion> Regions)
{
    public CliTypeIdentity Type => Site.Type;

    // Types the guarded code constructed before managed optimization that the optimized body no longer does
    // (ReachableMethodAnalysis.RequiredTypes).
    public ImmutableArray<CliTypeIdentity> RequiredTypes { get; init; } = [];
}
