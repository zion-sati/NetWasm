// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class ReceiverBlockOrdererTests
{
    [Fact]
    public void VisitsPredecessorsBeforeTheBlocksTheyReach()
    {
        // Two arms that join; a loop back to the entry's successor; code nothing reaches.
        var graph = Graph([
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
            (CilOperation.Branch, new CilOperand.BranchTarget(4)), (CilOperation.Nop, null),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
            (CilOperation.Return, null), (CilOperation.Return, null)]);

        var order = new ReceiverBlockOrderer().Order(graph);

        Assert.Equal(graph.Entry.Index, order[0]);
        Assert.Equal(graph.ReachableBlocks.Order(), order.Order());
        Assert.True(order.ToList().IndexOf(BlockAt(graph, 2)) < order.ToList().IndexOf(BlockAt(graph, 4)));
    }

    [Fact]
    public void VisitsHandlersAfterEveryBlockNormalFlowReaches()
    {
        var graph = Graph([(CilOperation.Leave, new CilOperand.BranchTarget(2)), (CilOperation.EndFinally, null), (CilOperation.Return, null)],
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null));

        var order = new ReceiverBlockOrderer().Order(graph);

        Assert.Equal([BlockAt(graph, 0), BlockAt(graph, 2), BlockAt(graph, 1)], order);
    }
}
