// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static DispatcherFixtures;

// The order a dispatcher's blocks are laid out in: every block after the blocks it transitions to when there is no cycle.
public sealed class DispatcherBlockOrdererTests
{
    private readonly DispatcherBlockOrderer _orderer = new();

    [Fact]
    public void NoBlocksAreAnAcyclicEmptyOrder()
    {
        var order = _orderer.Order([]);

        Assert.True(order.IsAcyclic);
        Assert.Empty(order.Blocks);
    }

    [Fact]
    public void ABlockComesAfterTheBlocksItTransitionsTo()
    {
        var order = _orderer.Order([Block(0, 1), Block(1, 2), Block(2, null)]);

        Assert.True(order.IsAcyclic);
        Assert.Equal([2, 1, 0], order.Blocks.Select(block => block.Occurrence.Block.Value));
    }

    // Of the blocks ready, the largest target goes first.
    [Fact]
    public void BlocksReadyTogetherGoLargestTargetFirst()
    {
        var order = _orderer.Order([Block(0, 2, 5), Block(2, null), Block(5, null), Block(3, null)]);

        Assert.Equal([5, 3, 2, 0], order.Blocks.Select(block => block.Occurrence.Block.Value));
    }

    [Fact]
    public void EightBlocksWithForwardAndBackwardNumbersAreLaidOutTopologically()
    {
        var order = _orderer.Order(
            [Block(0, 4), Block(1, 2), Block(2, 3), Block(3, 6), Block(4, 1), Block(5, 7), Block(6, 5), Block(7, null)]);

        Assert.True(order.IsAcyclic);
        Assert.Equal([7, 5, 6, 3, 2, 1, 4, 0], order.Blocks.Select(block => block.Occurrence.Block.Value));
    }

    // A transition to something that is not a block of the dispatcher, an exit for one, orders nothing.
    [Fact]
    public void ATransitionToNoBlockOrdersNothing()
    {
        var order = _orderer.Order([Block(0, 99), Block(1, null)]);

        Assert.True(order.IsAcyclic);
        Assert.Equal([1, 0], order.Blocks.Select(block => block.Occurrence.Block.Value));
    }

    [Fact]
    public void ACycleLaysTheBlocksOutInReverse()
    {
        var order = _orderer.Order([Block(0, 1), Block(1, 2), Block(2, 0), Block(3, null)]);

        Assert.False(order.IsAcyclic);
        Assert.Equal([3, 2, 1, 0], order.Blocks.Select(block => block.Occurrence.Block.Value));
    }
}
