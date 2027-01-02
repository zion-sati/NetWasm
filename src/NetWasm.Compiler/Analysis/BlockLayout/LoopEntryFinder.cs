// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal sealed class LoopEntryFinder(IControlFlowDominanceAnalyzer dominance, ILoopNestForestBuilder loops) : ILoopEntryFinder
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ILoopNestForestBuilder _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public IEnumerable<LoopEntry> Find(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        if (_loops.Build(graph, dominators) is not { } forest) return [];
        return forest.Nests
            // A protected block is entered from the code before it alone, so no copy could go on to one.
            .Where(nest => graph.Successors[nest.Header] is [var next] && !graph.ProtectedEntries.Contains(next) && nest.Children.Any(child => child.Header == next))
            .Select(nest => new LoopEntry(nest.Header, graph.Successors[nest.Header][0],
                [.. graph.Predecessors[nest.Header].Where(block => dominators.Contains(block) && dominators.Dominates(nest.Header, block))]))
            .Where(entry => entry.Latches.All(latch => HasRoom(graph, latch, entry.Header)));
    }

    // At a branch to the header, or between the header and the block that runs into it. Both have the header's handlers: only
    // the block laid out before a protected block enters it, so none in a loop that starts with one does.
    private static bool HasRoom(ControlFlowGraph graph, int latch, int header)
    {
        var last = graph.Blocks[latch].Terminator;
        return last.Operation == CilOperation.Branch ||
            ControlTransfers.FallsThrough(last) && !CilOperands.BranchTargets(last.Operand).Contains(graph.Blocks[header].StartOffset);
    }
}
