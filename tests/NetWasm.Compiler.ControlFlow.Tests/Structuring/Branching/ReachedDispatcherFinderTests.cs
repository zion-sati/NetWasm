// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The dispatcher of the join, when an arm reaches it before the join.
public sealed class ReachedDispatcherFinderTests
{
    private static readonly ConditionalArms Arms = new(1, 2);
    private readonly ControlFlowStructuringState _state = State(Chain());

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void AnArmReachesTheJoinsDispatcher(int reaching, int searches)
    {
        ImmutableHashSet<int> dispatcher = [5, 6];
        _state.DispatchersByNode[6] = dispatcher;
        var reachable = new FixedReachableBlocks(new() { [reaching] = [reaching, 5] });

        Assert.Same(dispatcher, new ReachedDispatcherFinder(reachable).Find(_state, Arms, 6, [1, 2, 5]));

        Assert.Equal(searches, reachable.Searches.Count);
        Assert.All(reachable.Searches, search => Assert.Equal((6, "1,2,5"), (search.Stop, search.Allowed)));
    }

    [Fact]
    public void NoArmReachesIt()
    {
        _state.DispatchersByNode[6] = [5, 6];
        var reachable = new FixedReachableBlocks([]);

        Assert.Null(new ReachedDispatcherFinder(reachable).Find(_state, Arms, 6, [1, 2]));

        Assert.Equal([1, 2], reachable.Searches.Select(search => search.Start));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void WithoutAJoinInADispatcherNothingIsSearched(int? join)
    {
        _state.DispatchersByNode[6] = [5, 6];
        var reachable = new FixedReachableBlocks([]);

        Assert.Null(new ReachedDispatcherFinder(reachable).Find(_state, Arms, join, [1, 2]));

        Assert.Empty(reachable.Searches);
    }
}
