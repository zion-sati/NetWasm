// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// The blocks every exit reaches without leaving the allowed blocks or entering the loop, the nearest first.
public sealed class ExitJoinCandidateRankerTests
{
    private readonly ExitJoinCandidateRanker _ranker = new();

    private static int[] Offsets(ControlFlowGraph graph, IEnumerable<int> blocks) =>
        [.. blocks.Select(block => graph.GetBlock(block).StartOffset)];

    // From the exits at 5 and 7: 7 is 1 and 0 steps away, 10 is 2 and 1. The leave target 13 is outside the allowed
    // blocks, and the loop's blocks are never candidates.
    [Fact]
    public void TheNearestBlockEveryExitReachesComesFirst()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();

        var ranked = _ranker.Rank(graph, exits, loop, allowed);

        Assert.Equal([7, 10], Offsets(graph, ranked));
    }

    // Two blocks at the same total distance: the one whose greatest distance is smaller is first, though its index is
    // higher. The exits are at 2 and 6; block 13 is 1 and 3 steps away, block 15 is 2 and 2, and the block after both
    // (16) is 2 and 3.
    [Fact]
    public void TheSameTotalDistanceIsBrokenByTheGreatestDistance()
    {
        var graph = ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(13)),
            I(4, CilOperation.Nop),
            I(5, CilOperation.Branch, new CilOperand.BranchTarget(15)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Nop),
            I(9, CilOperation.Branch, new CilOperand.BranchTarget(15)),
            I(10, CilOperation.Nop),
            I(11, CilOperation.Branch, new CilOperand.BranchTarget(12)),
            I(12, CilOperation.Branch, new CilOperand.BranchTarget(13)),
            I(13, CilOperation.Nop),
            I(14, CilOperation.Branch, new CilOperand.BranchTarget(16)),
            I(15, CilOperation.Nop),
            I(16, CilOperation.Return)));
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        var ranked = _ranker.Rank(graph, [Block(2), Block(6)], [], graph.ReachableBlocks);

        Assert.Equal([15, 13, 16], Offsets(graph, ranked));
    }

    // Blocks at the same total and greatest distance are ordered by block. Exit 2 reaches 10 in one step and 8 in two;
    // exit 5 reaches 8 in one step and 10 in two, so the exits find them in opposite orders.
    [Fact]
    public void TheSameDistancesAreBrokenByTheLowerBlock()
    {
        var graph = ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(10)),
            I(4, CilOperation.Branch, new CilOperand.BranchTarget(8)),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            I(7, CilOperation.Branch, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Nop),
            I(9, CilOperation.Branch, new CilOperand.BranchTarget(11)),
            I(10, CilOperation.Nop),
            I(11, CilOperation.Return)));
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        var ranked = _ranker.Rank(graph, [Block(2), Block(5)], [], graph.ReachableBlocks);

        Assert.Equal([8, 10, 11], Offsets(graph, ranked));
    }

    [Fact]
    public void AtMostTheNearestSixtyFourAreRanked()
    {
        // Both exits go to a chain of seventy blocks, each a branch to the next, and then return.
        var instructions = new List<CilInstruction>
        {
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(3, CilOperation.Branch, new CilOperand.BranchTarget(4)),
        };
        for (var index = 0; index < 70; index++)
        {
            instructions.Add(I(4 + index, CilOperation.Branch, new CilOperand.BranchTarget(5 + index)));
        }
        instructions.Add(I(74, CilOperation.Return));
        var graph = ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, 1, [], [.. instructions]));
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        var ranked = _ranker.Rank(graph, [Block(2), Block(3)], [], graph.ReachableBlocks);

        Assert.Equal(64, ranked.Count);
        Assert.Equal(4, graph.GetBlock(ranked[0]).StartOffset);
        Assert.Equal(67, graph.GetBlock(ranked[^1]).StartOffset);
    }
}
