// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A branch back to a block that every path to it goes through closes a loop entered at that block. When no cycle is left
// without those branches, there is no other loop.
internal sealed class SingleEntryLoopProver(IControlFlowDominanceAnalyzer dominance) : ISingleEntryLoopProver
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public bool Prove(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var onward = graph.ReachableBlocks.ToDictionary(static block => block,
            block => graph.Successors[block].Where(successor => !dominators.Dominates(successor, block)).ToArray());
        // Blocks go once nothing left leads to them; a cycle's never do.
        var entering = onward.Values.SelectMany(static successors => successors).CountBy(static block => block)
            .ToDictionary(static count => count.Key, static count => count.Value);
        var ready = new Stack<int>(onward.Keys.Where(block => !entering.ContainsKey(block)));
        var gone = 0;
        while (ready.TryPop(out var block))
        {
            gone++;
            foreach (var successor in onward[block])
            {
                if (--entering[successor] == 0) ready.Push(successor);
            }
        }
        return gone == onward.Count;
    }
}
