// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchGraphs;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeComparisonGuardFinderTests
{
    private static readonly CliTypeIdentity X = TypeComparisonSiteFinderTests.X;

    // The nested body's tests are the branches at 1 and 3; the equal edge of a brfalse that falls through leads to the
    // block after it (instruction 2 and 4), which only the test reaches.
    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    public void TheFallThroughEdgeLeadsToTheBlockItGuards(int branch, int guardedInstruction)
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);

        var guarded = Finder().Find(graph, NestedTree(graph), Site(branch, false), blocks);

        Assert.Equal(blocks[guardedInstruction], guarded);
    }

    // The taken edge of both tests leads to the return, which both and the nop reach: a join guards nothing.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void AnEqualEdgeIntoAJoinGuardsNothing(int branch)
    {
        var graph = GraphOf(Nested());

        Assert.Null(Finder().Find(graph, NestedTree(graph), Site(branch, true), BlockOf(graph)));
    }

    [Fact]
    public void AnAnswerNeverTestedGuardsNothing()
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);

        Assert.Null(Finder().Find(graph, NestedTree(graph), Site(-1, true), blocks));
    }

    [Fact]
    public void AComparisonInUnreachableCodeGuardsNothing()
    {
        var graph = GraphOf(Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.Return),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.Return)));
        var blocks = BlockOf(graph);

        Assert.Null(Finder().Find(graph, Tree(graph, (blocks[0], null)), Site(3, false), blocks));
    }

    [Fact]
    public void ABranchWhoseEdgesMeetGuardsNothing()
    {
        var graph = GraphOf(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(2)),
            Instruction(2, CilOperation.Return)));
        var blocks = BlockOf(graph);
        var tree = Tree(graph, (blocks[0], null), (blocks[2], blocks[0]));

        Assert.Null(Finder().Find(graph, tree, Site(1, true), blocks));
    }

    // A block another block dominates before the comparison does is no block the comparison guards.
    [Fact]
    public void ABlockTheComparisonDoesNotDominateIsNotGuarded()
    {
        var graph = GraphOf(Nested());
        var blocks = BlockOf(graph);
        var tree = Tree(graph, (blocks[0], null), (blocks[2], null), (blocks[4], blocks[2]), (blocks[5], blocks[0]));

        Assert.Null(Finder().Find(graph, tree, Site(1, false), blocks));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var graph = GraphOf(Nested());
        var tree = NestedTree(graph);
        var site = Site(1, false);
        var blocks = BlockOf(graph);

        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, tree, site, blocks));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(graph, null!, site, blocks));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(graph, tree, null!, blocks));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(graph, tree, site, null!));
    }

    private static TypeComparisonGuardFinder Finder() => new();

    // The nested body's tree: the first test dominates the second and the return, and the second the nop.
    private static NetWasm.Compiler.ControlFlow.DominatorTree NestedTree(NetWasm.Compiler.ControlFlow.ControlFlowGraph graph)
    {
        var blocks = BlockOf(graph);
        return Tree(graph, (blocks[0], null), (blocks[2], blocks[0]), (blocks[4], blocks[2]), (blocks[5], blocks[0]));
    }

    private static TypeComparisonSite Site(int branch, bool takenWhenEqual) =>
        new(X, [], []) { Branch = branch, TakenWhenEqual = takenWhenEqual };
}
