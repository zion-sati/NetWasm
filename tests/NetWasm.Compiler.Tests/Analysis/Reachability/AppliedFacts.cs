// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

// Notes what a method's or a group's applier passes on, in order.
internal sealed class AppliedFacts : IReachabilityInstructionApplier, IReachableCatchTypeApplier
{
    public List<object> Applied { get; } = [];

    public void Apply(ReachabilitySession session, ReachabilityInstructionAnalysis analysis) => Applied.Add(analysis);

    public void Apply(ReachabilitySession session, ImmutableArray<CilExceptionRegion> regions) => Applied.Add(regions);
}
