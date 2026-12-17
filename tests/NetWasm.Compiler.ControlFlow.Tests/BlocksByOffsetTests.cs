// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

// A graph's blocks by start offset, searched over the blocks in offset order or over their sorted indexes.
public sealed class BlocksByOffsetTests
{
    private static BasicBlock Block(int index, int offset) =>
        new(index, offset, [new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None())]);

    [Fact]
    public void BlocksInOffsetOrderAreFoundWhereTheyStart()
    {
        var blocks = new BlocksByOffset([Block(0, 0), Block(1, 4), Block(2, 9)]);

        Assert.Equal(1, blocks[4].Index);
        Assert.Equal(0, blocks[0].Index);
        Assert.Equal(2, blocks[9].Index);
        Assert.False(blocks.TryGet(5, out _));
        Assert.False(blocks.TryGet(10, out _));
        Assert.Throws<KeyNotFoundException>(() => blocks[-1]);
        Assert.False(new BlocksByOffset([]).TryGet(0, out _));
    }

    [Fact]
    public void BlocksOutOfOffsetOrderAreFoundThroughTheirSortedIndexes()
    {
        var blocks = new BlocksByOffset([Block(0, 0), Block(1, 12), Block(2, 4), Block(3, 8)]);

        Assert.Equal(2, blocks[4].Index);
        Assert.Equal(3, blocks[8].Index);
        Assert.Equal(1, blocks[12].Index);
        Assert.False(blocks.TryGet(6, out _));
    }

    [Fact]
    public void TwoBlocksAtOneOffsetAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new BlocksByOffset([Block(0, 4), Block(1, 0), Block(2, 4)]));
    }

    [Fact]
    public void ARegionOffsetNoBlockStartsAtIsNoProtectedEntry()
    {
        var body = Body(CliValueKind.Void, 1, [], I(0, CilOperation.Nop), I(1, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 7, 1, null, null)],
        };
        var block = new BasicBlock(0, 0, body.Instructions);
        var graph = new ControlFlowGraph(body, [block], new Dictionary<int, ImmutableArray<int>> { [0] = [] },
            new Dictionary<int, ImmutableArray<int>> { [0] = [] }, new Dictionary<int, ImmutableArray<int>>(),
            new Dictionary<int, ImmutableArray<int>>(), [0]);

        Assert.Equal([0], graph.ProtectedEntries);
        Assert.Same(graph.ProtectedEntries, graph.ProtectedEntries);
    }

    [Fact]
    public void EveryBlockIsOneSharedSetUpToTheLimitAndItsOwnAbove()
    {
        Assert.Same(EveryBlock.Of(3), EveryBlock.Of(3));
        Assert.Equal([0, 1, 2], EveryBlock.Of(3).Order());
        Assert.Empty(EveryBlock.Of(0));
        Assert.NotSame(EveryBlock.Of(EveryBlock.SharedLimit + 1), EveryBlock.Of(EveryBlock.SharedLimit + 1));
        Assert.Equal(EveryBlock.SharedLimit + 1, EveryBlock.Of(EveryBlock.SharedLimit + 1).Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => EveryBlock.Of(-1));
    }
}
