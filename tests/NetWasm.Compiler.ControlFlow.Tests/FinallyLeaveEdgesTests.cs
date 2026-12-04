// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

// A leave goes through each finally it exits, the innermost first, then to its target: the graph's finally edges run
// from the block the leave ends to the first finally, from the blocks ending each finally in its endfinally to the next,
// and from the last to the target. A fault's end is no finally's, a leave inside its try exits nothing, and a finally
// that never reaches its endfinally goes nowhere.
public sealed class FinallyLeaveEdgesTests
{
    [Fact]
    public void ALeaveGoesThroughTheFinallyHandlersItExitsInnermostFirst()
    {
        var body = Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),     // inner and outer try
            I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(6)),     // exits the inner try
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(12)),    // exits both
            I(4, CilOperation.Nop),                                       // inner finally
            I(5, CilOperation.EndFinally),
            I(6, CilOperation.Nop),                                       // the outer try, after the inner one
            I(7, CilOperation.LoadArgument, new CilOperand.Index(0)),     // a fault's try, in the outer try
            I(8, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(9, CilOperation.EndFinally),                                // fault
            I(10, CilOperation.Nop),                                      // outer finally
            I(11, CilOperation.EndFinally),
            I(12, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 2, null, null),
                new CilExceptionRegion(CilExceptionRegionKind.Fault, 7, 2, 9, 1, null, null),
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 10, 10, 2, null, null),
            ],
        };
        var graph = ControlFlowGraphBuilder.Build(body);
        int B(int offset) => graph.GetBlockAtOffset(offset).Index;

        Assert.Equal([B(4)], graph.FinallySuccessors[B(2)]);
        Assert.Equal([B(4)], graph.FinallySuccessors[B(3)]);
        Assert.Equal([B(6), B(10)], graph.FinallySuccessors[B(4)]);
        Assert.Equal([B(10)], graph.FinallySuccessors[B(7)]);
        Assert.Empty(graph.FinallySuccessors[B(9)]);
        Assert.Equal([B(12)], graph.FinallySuccessors[B(10)]);
        Assert.Equal([B(2), B(3)], graph.FinallyPredecessors[B(4)]);
        Assert.Equal([B(4), B(7)], graph.FinallyPredecessors[B(10)]);
        Assert.Equal([B(10)], graph.FinallyPredecessors[B(12)]);
        Assert.Empty(graph.FinallyPredecessors[B(0)]);
    }

    [Fact]
    public void ALeaveInsideItsTryExitsNothingAndAFinallyThatThrowsGoesNowhere()
    {
        var body = Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(1)),     // stays in the try
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.LoadNull),                                  // finally
            I(3, CilOperation.Throw),
            I(4, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 2, null, null)],
        };
        var graph = ControlFlowGraphBuilder.Build(body);
        int B(int offset) => graph.GetBlockAtOffset(offset).Index;

        Assert.Empty(graph.FinallySuccessors[B(0)]);
        Assert.Equal([B(2)], graph.FinallySuccessors[B(1)]);
        Assert.Empty(graph.FinallySuccessors[B(2)]);
        Assert.Empty(graph.FinallyPredecessors[B(4)]);
    }

    [Fact]
    public void AMethodWithoutAFinallyHasNoFinallyEdges()
    {
        var body = Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(3, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 1, 1, 2, Key(0x02000002), null)],
        };
        var graph = ControlFlowGraphBuilder.Build(body);

        foreach (var block in graph.Blocks)
        {
            Assert.Empty(graph.FinallySuccessors[block.Index]);
            Assert.Empty(graph.FinallyPredecessors[block.Index]);
        }
    }
}
