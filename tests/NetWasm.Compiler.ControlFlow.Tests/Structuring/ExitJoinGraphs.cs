// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// The loops whose exits the join tests look for a join of.
internal static class ExitJoinGraphs
{
    internal static TerminatingExitJoinFinder Finder() => new(new ExitJoinCandidateRanker(), new ExitJoinPathVerifier());

    internal static (ControlFlowGraph Graph, int[] Exits, ImmutableHashSet<int> Loop, ImmutableHashSet<int> Allowed)
        Protected(CilOperation conditionExitEnd = CilOperation.Leave)
    {
        var graph = ControlFlowGraphBuilder.Build(Body(conditionExitEnd));
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;
        var allowed = graph.Blocks.Where(block => block.StartOffset < 11).Select(block => block.Index).ToImmutableHashSet();
        return (graph, [Block(5), Block(7)], [Block(1), Block(3)], allowed);
    }

    // try {
    //   0: br 3
    //   1: (loop) ldarg; brfalse 5     the loop's other exit goes straight to 7
    //   3: ldarg; brtrue 1             the condition: back to 1, or out to 5
    //   5: ldarg; brfalse 7            the condition's exit: on to 7, or leave the protected block
    //   ...: leave 11
    //   7: nop ... 9: leave 11
    // } finally { 11-12 }
    private static CilMethodBody Body(CilOperation conditionExitEnd) =>
        ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(9)),
            I(7, CilOperation.Nop),
            I(8, CilOperation.Branch, new CilOperand.BranchTarget(10)),
            I(9, conditionExitEnd, new CilOperand.BranchTarget(conditionExitEnd == CilOperation.Leave ? 13 : 1)),
            I(10, CilOperation.Leave, new CilOperand.BranchTarget(13)),
            I(11, CilOperation.Nop),
            I(12, CilOperation.EndFinally),
            I(13, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 11, 11, 2, null, null)],
        };

    // Without a protected block: the condition's exit goes on to 7 or ends at 9.
    internal static ControlFlowGraph Unprotected(CilOperation conditionExitEnd) =>
        ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(9)),
            I(7, CilOperation.Nop),
            I(8, CilOperation.Return),
            I(9, conditionExitEnd)));

    // The same loop in a finally handler: the exits are at 6 and 8, the loop at 2 and 4, and the handler's blocks are the
    // allowed ones.
    internal static (ControlFlowGraph Graph, int[] Exits, ImmutableHashSet<int> Loop, ImmutableHashSet<int> Allowed) Handler()
    {
        var graph = ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Nop),
            I(9, CilOperation.EndFinally),
            I(10, CilOperation.EndFinally),
            I(11, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 10, null, null)],
        });
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;
        var handler = graph.Blocks.Where(block => block.StartOffset is >= 1 and < 11).Select(block => block.Index).ToImmutableHashSet();
        return (graph, [Block(6), Block(8)], [Block(2), Block(4)], handler);
    }

    // A loop in a catch handler, the condition's exit going on to 8, which leaves the handler, or ending it at 10 with a
    // rethrow: both ends of the region. The exits are at 6 and 8, the loop at 2 and 4.
    internal static (ControlFlowGraph Graph, int[] Exits, ImmutableHashSet<int> Loop, ImmutableHashSet<int> Allowed) CatchHandler()
    {
        var graph = ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Nop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(10, CilOperation.Rethrow),
            I(11, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 1, 1, 10, Key(0x02000002), null)],
        });
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;
        var handler = graph.Blocks.Where(block => block.StartOffset is >= 1 and < 11).Select(block => block.Index).ToImmutableHashSet();
        return (graph, [Block(6), Block(8)], [Block(2), Block(4)], handler);
    }

    // 0: ldarg; brfalse 2 or on to 2. 2: ldarg; brfalse 5, or on to 4: br 7. 5: nop; br 7. 7: return.
    internal static ControlFlowGraph Branching() =>
        ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(2)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            I(4, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            I(5, CilOperation.Nop),
            I(6, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.Return)));
}
