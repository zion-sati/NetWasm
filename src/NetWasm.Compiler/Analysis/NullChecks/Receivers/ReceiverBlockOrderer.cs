// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

// Reverse postorder over normal edges from the entry, so every predecessor a block
// has outside a loop comes before it; then the reachable blocks only exceptional
// edges reach (handlers and filters), in order.
internal sealed class ReceiverBlockOrderer : IReceiverBlockOrderer
{
    public IReadOnlyList<int> Order(ControlFlowGraph graph)
    {
        var order = new List<int>(graph.Blocks.Length);
        var seen = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, int Next)>();
        pending.Push((graph.Entry.Index, 0));
        while (pending.TryPop(out var frame))
        {
            var successors = graph.Successors[frame.Block];
            if (frame.Next < successors.Length)
            {
                pending.Push((frame.Block, frame.Next + 1));
                var successor = successors[frame.Next];
                if (graph.ReachableBlocks.Contains(successor) && seen.Add(successor)) pending.Push((successor, 0));
                continue;
            }
            order.Add(frame.Block);
        }
        order.Reverse();
        order.AddRange(graph.Blocks.Select(static block => block.Index)
            .Where(index => graph.ReachableBlocks.Contains(index) && !seen.Contains(index)));
        return order;
    }
}
