// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class ReachabilitySessionTests
{
    // What decides about failed checks and allocations differs between a program with a runtime and one without.
    [Fact]
    public void TheRulesAProgramsRuntimeDecidesAreRequired()
    {
        var world = new World();
        ReachabilitySession Session(IFailedCheckClassifier failedChecks, IAllocationMethodFinder allocations) =>
            new(new(), null!, world, world, ImmutableHashSet<EntityKey>.Empty, null, null, world, null!, world, world, world, world, world,
                world, world, null!, world, world, world, world, world, world, failedChecks, allocations);

        Assert.Throws<ArgumentNullException>("failedChecks", () => Session(null!, new RuntimeAllocationMethodFinder()));
        Assert.Throws<ArgumentNullException>("allocationMethods", () => Session(new ThrowingFailedChecks(), null!));
    }
}
