// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Blocks.BlockFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class ReachableBlockFinderTests
{
    private readonly ReachableBlockFinder _finder = new();

    // One-instruction blocks at offsets 0 to count-1.
    private int[] Reachable(int count, ImmutableArray<int>[] successors, params CilExceptionRegion[] regions)
    {
        var cut = Cut([.. Enumerable.Range(0, count).Select(offset => new[] { I(offset, CilOperation.Nop) })]);
        var body = Method([.. cut.Blocks.SelectMany(block => block.Instructions)]) with { ExceptionRegions = [.. regions] };
        return [.. _finder.Find(body, cut, successors).Order()];
    }

    [Fact]
    public void ABlockNothingGoesToIsNotReached() =>
        Assert.Equal([0, 2], Reachable(3, [[2], [], []]));

    [Fact]
    public void EveryBlockReachedIsEveryBlock() =>
        Assert.Equal([0, 1], Reachable(2, [[1], []]));

    [Fact]
    public void AReachedTryBringsItsFilterAndHandlerAndThoseAroundIt() =>
        Assert.Equal([0, 2, 3, 4], Reachable(6, [[], [], [], [], [], []], Filtered(0, 1, 2, 3), Catch(0, 2, 4)));

    [Fact]
    public void ATryNothingReachesBringsNothing() =>
        Assert.Equal([0], Reachable(3, [[], [], []], Catch(1, 1, 2)));

    [Fact]
    public void TriesThatOverlapWithoutNestingAreTestedAtEachBlock()
    {
        ImmutableArray<int>[] successors = [[1], [2], [], [], [], [], [], []];

        // [0, 2) and [1, 3) overlap; block 7 is a try nothing reaches.
        Assert.Equal([0, 1, 2, 3, 4, 5], Reachable(8, successors, Catch(0, 2, 3), Filtered(1, 2, 4, 5), Catch(6, 1, 7)));
    }
}
