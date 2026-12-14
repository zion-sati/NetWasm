// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// A protected block's continuation that cannot complete normally: closed, ending in returns or throws, owned by no
// other continuation.
public sealed class TerminalContinuationFinderTests
{
    private readonly TerminalContinuationFinder _finder = new();

    // try { if (a) leave 9; if (a) leave 11; leave 16 } finally { }; 9: nop; ret; 11: if (a) { nop; ret } ret; 16: ret
    private static CilMethodBody Body(int secondFalseTarget = 15, int secondThen = 13) =>
        ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(16)),
            I(7, CilOperation.Nop),
            I(8, CilOperation.EndFinally),
            I(9, CilOperation.Nop),
            I(10, CilOperation.Return),
            I(11, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(12, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(secondFalseTarget)),
            I(13, CilOperation.Nop),
            I(14, secondThen == 13 ? CilOperation.Return : CilOperation.Branch,
                secondThen == 13 ? null : new CilOperand.BranchTarget(secondThen)),
            I(15, CilOperation.Return),
            I(16, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 7, 7, 2, null, null)],
        };

    [Fact]
    public void AClosedContinuationThatReturnsOnEveryPathIsTerminal()
    {
        var graph = ControlFlowGraphBuilder.Build(Body());

        var blocks = _finder.Find(graph, 11, 17, [9, 16], 0, 7);

        Assert.NotNull(blocks);
        Assert.Equal([11, 13, 15], blocks.Select(block => graph.GetBlock(block).StartOffset).Order());
    }

    [Fact]
    public void AContinuationReachingAnotherOnesBlocksIsNot()
    {
        var graph = ControlFlowGraphBuilder.Build(Body(secondFalseTarget: 16));

        Assert.Null(_finder.Find(graph, 11, 17, [9, 16], 0, 7));
    }

    [Fact]
    public void AContinuationLeavingItsRangeIsNot()
    {
        var graph = ControlFlowGraphBuilder.Build(Body());

        Assert.Null(_finder.Find(graph, 11, 15, [9, 16], 0, 7));
    }

    [Fact]
    public void AContinuationBranchingBackBeforeItsTargetIsNot()
    {
        var graph = ControlFlowGraphBuilder.Build(Body(secondThen: 9));

        Assert.Null(_finder.Find(graph, 11, 17, [16], 0, 7));
    }

    // try { if (a) leave 5; leave 11 } finally { }; 5: if (a) { try { 7: nop; br 7 } finally { } } 10: ret; 11: ret. The
    // continuation at 5 holds a protected block's start (7), which no continuation emitted behind a test may.
    [Fact]
    public void AContinuationHoldingAProtectedBlockIsNot()
    {
        var graph = ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(10)),
            I(7, CilOperation.Nop),
            I(8, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            I(9, CilOperation.EndFinally),
            I(10, CilOperation.Return),
            I(11, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null),
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 7, 2, 9, 1, null, null),
            ],
        });

        Assert.Null(_finder.Find(graph, 5, 11, [11], 0, 4));
    }
    // 0: nop; try { 1: if (a) leave 7; leave 11 } finally { }; 7: if (!a) goto 10 [or: if (a) goto 11]; nop; 10: br 0;
    // 11: ret. The continuation at 7 goes round the loop into the protected block again (through 0: a branch may not
    // enter it past its start), whose leave to 11 enters 11 at its target as the first leave does: the loop body of
    // JoinBlockTarget<T>.ConsumeOnePostponedMessage, a lock returning from inside.
    private static CilMethodBody LoopingBody(bool reachesTargetFirst) =>
        ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(5, CilOperation.Nop),
            I(6, CilOperation.EndFinally),
            I(7, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(8, reachesTargetFirst ? CilOperation.BranchIfTrue : CilOperation.BranchIfFalse,
                new CilOperand.BranchTarget(reachesTargetFirst ? 11 : 10)),
            I(9, CilOperation.Nop),
            I(10, CilOperation.Branch, new CilOperand.BranchTarget(0)),
            I(11, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 4, 5, 2, null, null)],
        };

    [Fact]
    public void AContinuationReachedOnlyByEnteringTheProtectedBlockAgainIsTerminal()
    {
        var graph = ControlFlowGraphBuilder.Build(LoopingBody(reachesTargetFirst: false));

        var blocks = _finder.Find(graph, 11, 12, [7], 1, 5);

        Assert.NotNull(blocks);
        Assert.Equal([11], blocks.Select(block => graph.GetBlock(block).StartOffset));
    }

    [Fact]
    public void AContinuationTheLoopReachesBeforeTheProtectedBlockIsNot()
    {
        var graph = ControlFlowGraphBuilder.Build(LoopingBody(reachesTargetFirst: true));

        Assert.Null(_finder.Find(graph, 11, 12, [7], 1, 5));
    }

    // Without the protected block's range, the walk goes through it to its leave and reaches the continuation.
    [Fact]
    public void TheWalkStopsOnlyInsideTheProtectedBlock()
    {
        var graph = ControlFlowGraphBuilder.Build(LoopingBody(reachesTargetFirst: false));

        Assert.Null(_finder.Find(graph, 11, 12, [7], 0, 0));
        Assert.Null(_finder.Find(graph, 11, 12, [7], 5, 7));
    }
}
