// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// The blocks a dispatcher's code goes on at, its handlers' code included.
public sealed class DispatcherExitFinderTests
{
    // 0: if (!argument) goto 12;  2: try { a throwing instruction; leave 9 }
    // catch { 4: nop; try { a throwing instruction; leave 8 } finally { } 8: leave 11 }  9: br 0  11: br 13  12: br 13  13: return
    private static readonly ControlFlowGraph s_graph = ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
        CliValueKind.Void,
        1,
        [],
        I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(12)),
        I(2, CilOperation.LoadArrayLength),
        I(3, CilOperation.Leave, new CilOperand.BranchTarget(9)),
        I(4, CilOperation.Nop),
        I(5, CilOperation.LoadArrayLength),
        I(6, CilOperation.Leave, new CilOperand.BranchTarget(8)),
        I(7, CilOperation.EndFinally),
        I(8, CilOperation.Leave, new CilOperand.BranchTarget(11)),
        I(9, CilOperation.Nop),
        I(10, CilOperation.Branch, new CilOperand.BranchTarget(0)),
        I(11, CilOperation.Branch, new CilOperand.BranchTarget(13)),
        I(12, CilOperation.Branch, new CilOperand.BranchTarget(13)),
        I(13, CilOperation.Return)) with
    {
        ExceptionRegions =
        [
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 5, 2, 7, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Catch, 2, 2, 4, 5, Key(0x02000002), null),
        ],
    });

    private readonly DispatcherExitFinder _finder = new();

    [Fact]
    public void AGraphAndADispatcherAreNeeded()
    {
        Assert.Throws<ArgumentNullException>("graph", () => { _finder.Find(null!, []); });
        Assert.Throws<ArgumentNullException>("dispatcher", () => { _finder.Find(s_graph, null!); });
    }

    // The loop 0, 2, 9 is left for 12, and by its catch for 11: the leave for 8 stays in the catch.
    [Fact]
    public void AHandlersLeavesAreWaysOut() => Assert.Equal([11, 12], Find([0, 2, 9]));

    // The same with a filter, 3 to 4, before the catch at 5 that leaves for 6: an exception reaches the filter's block.
    [Fact]
    public void AHandlersLeavesBehindAFilterAreWaysOut()
    {
        var graph = ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.LoadArrayLength),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.EndFilter),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(6)),
            I(6, CilOperation.Return),
            I(7, CilOperation.Branch, new CilOperand.BranchTarget(0))) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Filter, 1, 2, 5, 1, null, 3)],
        });

        var exits = _finder.Find(graph, [Index(0), Index(1), Index(7)]);

        Assert.Equal([6], exits.Select(block => graph.GetBlock(block).StartOffset));

        int Index(int offset) => graph.GetBlockAtOffset(offset).Index;
    }

    [Fact]
    public void AWayOutToTheDispatcherItselfIsNone() => Assert.Equal([12], Find([0, 2, 9, 11, 13]));

    private int[] Find(params int[] dispatcher) =>
        [.. _finder.Find(s_graph, [.. dispatcher.Select(Block)]).Select(block => s_graph.GetBlock(block).StartOffset)];

    private static int Block(int offset) => s_graph.GetBlockAtOffset(offset).Index;
}
