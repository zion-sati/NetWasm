// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class ChainHopSelectorTests
{
    private readonly ChainHopSelector _selector = new();

    [Fact]
    public void LeavesThatPassTheSameScopeShareItsAddedLeave()
    {
        var hops = _selector.Select(Nested, NestedExits(), NestedPassage());

        Assert.Equal([new ChainStep(0, 5)], hops.Added);
        Assert.Equal(new Dictionary<ChainStep, int> { [new ChainStep(0, 5)] = 1 }, hops.Sources);
        Assert.Equal(new Dictionary<int, ChainStep> { [1] = new ChainStep(0, 5), [3] = new ChainStep(0, 5) }, hops.FirstHops);
    }

    [Fact]
    public void TheLowestLeaveOfASharedHopIsItsSourceWhateverTheOrderOfTheExits()
    {
        var hops = _selector.Select(
            Nested,
            new Dictionary<int, LeaveExit> { [3] = new([2, 0], 5), [1] = new([1, 0], 5) },
            NestedPassage());

        Assert.Equal(1, hops.Sources[new ChainStep(0, 5)]);
    }

    [Fact]
    public void AnAddedLeaveReportsWhereItsFirstLeaveCameFrom()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Leave, 9) with { OriginalOffset = 7 }];

        var hops = _selector.Select(
            instructions,
            new Dictionary<int, LeaveExit> { [0] = new([2, 1, 0], 9) },
            new ScopePassage(new Dictionary<int, int> { [1] = 9, [0] = 9 }));

        Assert.Equal([new ChainStep(1, 9), new ChainStep(0, 9)], hops.Added);
        Assert.Equal(7, hops.Sources[new ChainStep(1, 9)]);
        Assert.Equal(7, hops.Sources[new ChainStep(0, 9)]);
        Assert.Equal(new Dictionary<int, ChainStep> { [0] = new ChainStep(1, 9) }, hops.FirstHops);
    }

    [Fact]
    public void ALeaveThroughAScopePassedTowardsTwoTargetsKeepsItsTarget()
    {
        var hops = _selector.Select(
            TwoTargets,
            new Dictionary<int, LeaveExit> { [0] = new([1, 0], 4), [2] = new([2, 0], 5) },
            new ScopePassage(new Dictionary<int, int> { [0] = ScopePassage.Several }));

        Assert.Empty(hops.Added);
        Assert.Empty(hops.Sources);
        Assert.Empty(hops.FirstHops);
    }

    [Fact]
    public void LeavesThroughOtherScopesAreStillChained()
    {
        var hops = _selector.Select(
            Nested,
            new Dictionary<int, LeaveExit> { [1] = new([1, 0], 5), [3] = new([2, 0], 6) },
            new ScopePassage(new Dictionary<int, int> { [0] = 5 }));

        Assert.Equal(new Dictionary<int, ChainStep> { [1] = new ChainStep(0, 5) }, hops.FirstHops);
    }
}
