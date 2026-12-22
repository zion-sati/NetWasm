// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The dominator tree of the reachable blocks over their normal and exceptional edges, rooted at the entry (and at any
// block nothing else reaches): a handler is dominated by what dominates its try, as it runs only when the try throws.
internal sealed class ExceptionalDominanceAnalyzer(IDominatorTreeBuilder dominators) : IExceptionalDominanceAnalyzer
{
    private readonly IDominatorTreeBuilder _dominators = dominators ?? throw new ArgumentNullException(nameof(dominators));

    public DominatorTree Analyze(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var blocks = graph.ReachableBlocks;
        var inbound = new Dictionary<int, ImmutableArray<int>>(graph.Blocks.Length);
        var outbound = new Dictionary<int, ImmutableArray<int>>(graph.Blocks.Length);
        var roots = new List<int>();
        foreach (var block in blocks)
        {
            inbound.Add(block, [.. graph.Predecessors[block].Concat(graph.ExceptionalPredecessors[block]).Where(blocks.Contains)]);
            outbound.Add(block, [.. graph.Successors[block].Concat(graph.ExceptionalSuccessors[block]).Where(blocks.Contains)]);
            if (block == graph.Entry.Index || inbound[block].IsEmpty) roots.Add(block);
        }
        return _dominators.Build(new DominanceProblem(blocks, roots,
            BlockEdgeDictionary.From(inbound, graph.Blocks.Length), BlockEdgeDictionary.From(outbound, graph.Blocks.Length)));
    }
}
