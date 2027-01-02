// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The join comes after the group: a block before it is the head of a loop around the group, whose code is laid out there.
// The dispatcher holds no code after the join, but for a block that ends the method: that code follows the join too, so
// it would be laid out for both. And no protected block in the dispatcher leaves for the join, as it leaves through the
// dispatcher, which then has to hold the join. A later protected block is not split between the dispatcher and what follows:
// every way into it passes its start, which no leave may target, so where a block inside it could be the join its start,
// which is nearer, could too.
internal sealed class ContinuationJoinVerifier : IContinuationJoinVerifier
{
    public bool Verify(ControlFlowGraph graph, PendingContinuationDispatcher pending, int join)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(pending);
        var joinOffset = graph.GetBlock(join).StartOffset;
        if (joinOffset < pending.Extent) return false;
        var blocks = BlocksStarting.ReachedBetween(graph, pending.Targets.Select(target => graph.GetBlockAtOffset(target).Index),
            Math.Min(pending.Extent, pending.Targets.Min()), pending.End, [join]);
        return !blocks.Any(block => graph.GetBlock(block).StartOffset > joinOffset && !graph.Successors[block].IsEmpty) &&
            !graph.Predecessors[join].Any(block => blocks.Contains(block) &&
                graph.GetBlock(block).Terminator.Operation == CilOperation.Leave);
    }
}
