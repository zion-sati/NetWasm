// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Blocks.BlockFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class CilControlFlowGraphBuilderCompositionTests
{
    [Fact]
    public void TheGraphIsWhatItsActorsAnswer()
    {
        var actors = new Actors();
        var builder = new CilControlFlowGraphBuilder(CreateExceptionRegionValidator(), actors, actors, actors, actors, actors);
        var body = Method(I(0, CilOperation.Return), I(1, CilOperation.Return));

        var graph = builder.Build(body);

        Assert.Same(actors.Leaders, actors.CutBy);
        Assert.Equal(2, actors.End);
        Assert.Equal(actors.Cut.Blocks, graph.Blocks);
        Assert.Equal([1], graph.Successors[0]);
        Assert.Equal([0], graph.Predecessors[1]);
        Assert.Equal([0], graph.ExceptionalSuccessors[1]);
        Assert.Equal([1], graph.ExceptionalPredecessors[0]);
        Assert.Equal([1], graph.ReachableBlocks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void EveryCollaboratorIsRequired(int missing)
    {
        var actors = new Actors();

        Assert.Throws<ArgumentNullException>(() => new CilControlFlowGraphBuilder(
            missing == 0 ? null! : CreateExceptionRegionValidator(),
            missing == 1 ? null! : actors,
            missing == 2 ? null! : actors,
            missing == 3 ? null! : actors,
            missing == 4 ? null! : actors,
            missing == 5 ? null! : actors));
    }

    private sealed class Actors : IBlockLeaderFinder, IBasicBlockCutter, IBlockSuccessorFinder,
        IExceptionalSuccessorFinder, IReachableBlockFinder
    {
        public bool[] Leaders { get; } = [true, true, false];
        public CutBlocks Cut { get; } = BlockFixtures.Cut([I(0, CilOperation.Return)], [I(1, CilOperation.Return)]);
        public bool[]? CutBy { get; private set; }
        public int End { get; private set; }

        bool[] IBlockLeaderFinder.Find(CilMethodBody methodBody, int endOffset)
        {
            End = endOffset;
            return Leaders;
        }

        CutBlocks IBasicBlockCutter.Cut(ImmutableArray<CilInstruction> instructions, bool[] leaders)
        {
            CutBy = leaders;
            return Cut;
        }

        ImmutableArray<int>[] IBlockSuccessorFinder.Find(CilMethodBody methodBody, CutBlocks blocks) => [[1], []];

        ImmutableArray<int>[] IExceptionalSuccessorFinder.Find(CilMethodBody methodBody, CutBlocks blocks) => [[], [0]];

        ImmutableHashSet<int> IReachableBlockFinder.Find(CilMethodBody body, CutBlocks blocks, ImmutableArray<int>[] successors) => [1];
    }
}
