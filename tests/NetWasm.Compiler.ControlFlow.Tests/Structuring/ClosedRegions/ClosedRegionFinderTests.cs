// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ClosedRegions;

// Blocks 0 to 9: 0 is the entry, 1 starts a diamond of 2 and 3 that meets in 4, whose edge goes to 9; 5 goes to 8 alone.
public sealed class ClosedRegionFinderTests
{
    private static readonly (int From, int To)[] Diamond = [(0, 1), (1, 2), (1, 3), (2, 4), (3, 4), (4, 9), (0, 5), (5, 8)];

    [Theory]
    [InlineData(1, 9, "True: 1 2 3 4")]
    [InlineData(5, 9, "False: 5")]
    [InlineData(9, 9, "True: ")]
    [InlineData(8, 9, "False: ")]
    [InlineData(1, null, null)]
    [InlineData(2, 9, null)]
    public void ARegionEndsAtTheJoinOrATerminalAndIsEnteredOnlyAtItsStart(int start, int? join, string? region) =>
        Assert.Equal(region, Find(Diamond, start, join));

    [Fact]
    public void ItsBlocksAreAllowedAndNotReserved()
    {
        Assert.Null(Find(Diamond, 1, 9, allowed: [1, 2, 3]));
        Assert.Null(Find(Diamond, 1, 9, reserved: 3));
        Assert.Null(Find(Diamond, 1, 9, reserved: 1));
    }

    [Fact]
    public void AnEdgeIntoItFromElsewhereOpensIt()
    {
        Assert.Null(Find([.. Diamond, (5, 3)], 1, 9));
        Assert.Null(Find([.. Diamond, (6, 1)], 1, 9));
        Assert.Equal("True: 1 2 3 4", Find([.. Diamond, (4, 1)], 1, 9));
    }

    private static string? Find((int From, int To)[] edges, int start, int? join, ImmutableHashSet<int>? allowed = null, int reserved = -1)
    {
        var bounds = new RegionBounds(join, allowed ?? [1, 2, 3, 4, 5, 6, 7], [8]);
        return new ClosedRegionFinder(new Reserves(reserved)).Find(State(edges), start, new HashSet<int> { 0 }, bounds) is { } region
            ? $"{region.ReachesJoin}: {string.Join(" ", region.Blocks.Order())}"
            : null;
    }

    private static ControlFlowStructuringState State((int From, int To)[] edges)
    {
        var none = Enumerable.Range(0, 10).ToImmutableDictionary(block => block, _ => ImmutableArray<int>.Empty);
        var graph = new ControlFlowGraph(
            ControlFlowStructuringStateTestFactory.Create().Graph.MethodBody,
            [.. Enumerable.Range(0, 10).Select(block => new BasicBlock(block, block, []))],
            none.ToDictionary(pair => pair.Key, pair => edges.Where(edge => edge.From == pair.Key).Select(edge => edge.To).ToImmutableArray()),
            none.ToDictionary(pair => pair.Key, pair => edges.Where(edge => edge.To == pair.Key).Select(edge => edge.From).ToImmutableArray()),
            none,
            none,
            [.. Enumerable.Range(0, 10)]);
        return new(new ValidatedControlFlowGraph(
            graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private sealed class Reserves(int reserved) : IReservedBlockClassifier
    {
        public bool IsReserved(ControlFlowStructuringState state, int block, ImmutableHashSet<int> terminals) => block == reserved;
    }
}
