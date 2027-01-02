// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

public sealed class LoopConditionChooserTests
{
    [Fact]
    public void RejectsMissingSelection() =>
        Assert.Throws<ArgumentNullException>(() => Choose(new LoopConditionChooser(), null!));

    [Fact]
    public void ChoosesHeaderCondition()
    {
        var graph = Graph(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(0)),
            I(3, CilOperation.Return));

        Assert.Equal(0, Choose(new LoopConditionChooser(), new(graph, [0, 1], 0)));
    }

    [Fact]
    public void ChoosesUniqueRotatedPostTest()
    {
        var graph = Graph(
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(3, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(6, CilOperation.Return));

        Assert.Equal(3, Choose(new LoopConditionChooser(), new(graph, [1, 2, 3], 2)));
    }

    [Fact]
    public void ReturnsNoSingleConditionForMultipleBoundaryTests()
    {
        var graph = Graph(
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(3, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            I(6, CilOperation.Branch, new CilOperand.BranchTarget(8)),
            I(7, CilOperation.Return),
            I(8, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(9, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(10, CilOperation.Return));

        Assert.Null(Choose(new LoopConditionChooser(), new(graph, [1, 2, 3, 4, 6], 2)));
    }

    // Header 1 goes to block 2 or straight to block 3, and both of those leave the loop: block 2's continuation shares
    // block 3 with the path around it, so only block 3 splits the loop.
    [Fact]
    public void ChoosesOnlyBoundaryThatPartitionsMultipleTests()
    {
        var graph = Graph(
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(7, CilOperation.Return));

        Assert.Equal(3, Choose(new LoopConditionChooser(), new(graph, [1, 2, 3], 1)));
    }

    // Block 2 leaves the loop, but block 3 also branches back to it: it is the test of an inner loop.
    [Fact]
    public void ReturnsNoConditionForATestAnInnerLoopComesBackTo()
    {
        var graph = Graph(
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(6, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(7, CilOperation.Return));

        Assert.Null(Choose(new LoopConditionChooser(), new(graph, [1, 2, 3, 4], 1)));
    }

    // Blocks 2 and 4 both leave the loop and split it, and block 2 is an inner loop's test. Two choices are none, though
    // only block 4 could be taken.
    [Fact]
    public void AnInnerLoopsTestStillCountsAsAChoice()
    {
        var graph = Graph(
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(8, CilOperation.Return));

        Assert.Null(Choose(new LoopConditionChooser(), new(graph, [1, 2, 3, 4], 1)));
    }

    [Fact]
    public void ReturnsNoConditionForAnUnconditionalCycle()
    {
        var graph = Graph(
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(1)));

        Assert.Null(Choose(new LoopConditionChooser(), new(graph, [1], 1)));
    }

    private static int? Choose<TChooser>(
        TChooser chooser,
        LoopConditionSelection selection)
        where TChooser : ILoopConditionChooser => chooser.Choose(selection);

    private static ControlFlowGraph Graph(params CilInstruction[] instructions) =>
        CreateGraphBuilder().Build(Body(CliValueKind.Void, 1, [], instructions));
}
