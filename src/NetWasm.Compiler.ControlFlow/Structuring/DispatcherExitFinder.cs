// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Where a dispatcher's blocks branch or leave to outside it, and where the handlers of the protected blocks in it leave to:
// a handler's blocks are none of the dispatcher's, but its code runs inside the dispatcher all the same, behind its filter
// where it has one. The handler of a protected block around the dispatcher is among them: it leaves for blocks outside that
// protected block, which none of the code laid out inside it goes on at.
internal sealed class DispatcherExitFinder : IDispatcherExitFinder
{
    public int[] Find(ControlFlowGraph graph, ImmutableHashSet<int> dispatcher)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(dispatcher);
        return [.. dispatcher.SelectMany(block => graph.Successors[block])
            .Concat(HandlerExits(graph, dispatcher.SelectMany(block => graph.ExceptionalSuccessors[block]).Distinct()))
            .Where(block => !dispatcher.Contains(block))
            .Distinct()
            .Order()];
    }

    private static List<int> HandlerExits(ControlFlowGraph graph, IEnumerable<int> entries)
    {
        var exits = new List<int>();
        foreach (var entry in entries)
        {
            if (graph.RegionRanges.HandlerEnteredAt(graph.GetBlock(entry).StartOffset) is not var (start, end)) continue;
            var first = graph.GetBlockAtOffset(start).Index;
            var seen = new HashSet<int> { first };
            var pending = new Stack<int>([first]);
            while (pending.TryPop(out var block))
            {
                foreach (var next in graph.Successors[block])
                {
                    if (!seen.Add(next)) continue;
                    if (graph.GetBlock(next).StartOffset is var offset && offset >= start && offset < end) pending.Push(next);
                    else exits.Add(next);
                }
            }
        }
        return exits;
    }
}
