// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchGraphs;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeSwitchRegionAssignerTests
{
    [Fact]
    public void WithNoGuardedBlockNothingIsInARegion()
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);

        Assert.Equal([0, 0, 0, 0], Assigner().Assign(graph, Chain(graph), new Dictionary<int, int>()));
    }

    // Block 0 dominates the others; block 1 (the inner test) dominates the nop.
    [Fact]
    public void ARegionIsTheGuardedBlockAndWhatItDominates()
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);

        var regions = Assigner().Assign(graph, Chain(graph), new Dictionary<int, int> { [blocks[2]] = 0 });

        Assert.Equal(1, regions[blocks[2]]);
        Assert.Equal(1, regions[blocks[4]]);
        Assert.Equal(0, regions[blocks[0]]);
        Assert.Equal(0, regions[blocks[5]]);
    }

    [Fact]
    public void ARegionInsideAnotherIsTheInnermost()
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);

        var regions = Assigner().Assign(graph, Chain(graph), new Dictionary<int, int> { [blocks[2]] = 0, [blocks[4]] = 1 });

        Assert.Equal(1, regions[blocks[2]]);
        Assert.Equal(2, regions[blocks[4]]);
        Assert.Equal(0, regions[blocks[5]]);
    }

    [Fact]
    public void ABlockOfAnotherRootHasItsOwnRegion()
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);
        var tree = Tree(graph, (blocks[0], null), (blocks[2], blocks[0]), (blocks[4], blocks[2]), (blocks[5], null));

        var regions = Assigner().Assign(graph, tree, new Dictionary<int, int> { [blocks[5]] = 0 });

        Assert.Equal([0, 0, 0, 1], regions);
    }

    [Fact]
    public void ABlockNothingReachesIsInNoRegion()
    {
        var graph = GraphOf(Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.Return),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(3, CilOperation.Return)));
        var blocks = BlockOf(graph);

        var regions = Assigner().Assign(graph, Tree(graph, (blocks[0], null)), new Dictionary<int, int> { [blocks[0]] = 0 });

        Assert.Equal([1, 0], regions);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var graph = GraphOf(Nested());
        var tree = Chain(graph);
        var guarded = new Dictionary<int, int>();

        Assert.Throws<ArgumentNullException>(() => Assigner().Assign(null!, tree, guarded));
        Assert.Throws<ArgumentNullException>(() => Assigner().Assign(graph, null!, guarded));
        Assert.Throws<ArgumentNullException>(() => Assigner().Assign(graph, tree, null!));
    }

    // The nested body's tree: 0 dominates 1 and 3, and 1 dominates the nop block 2.
    private static NetWasm.Compiler.ControlFlow.DominatorTree Chain(NetWasm.Compiler.ControlFlow.ControlFlowGraph graph)
    {
        var blocks = BlockOf(graph);
        return Tree(graph, (blocks[0], null), (blocks[2], blocks[0]), (blocks[4], blocks[2]), (blocks[5], blocks[0]));
    }

    private static TypeSwitchRegionAssigner Assigner() => new();
}
