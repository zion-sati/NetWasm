// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops;

// A loop of a reducible graph with the loops directly inside it: its header, the blocks in no loop inside it (the header
// first), and its levels of loops, itself included.
internal sealed record LoopNest(int Header, ImmutableArray<int> Own, ImmutableArray<LoopNest> Children, int Height);

// A reducible graph's loops, innermost first (a loop inside another comes before it), with each block's innermost loop.
internal sealed record LoopNestForest(ImmutableArray<LoopNest> Nests, IReadOnlyDictionary<int, LoopNest> Innermost);

internal interface ILoopNestForestBuilder
{
    // The graph's loop nesting forest, or null when the graph is irreducible.
    LoopNestForest? Build(ControlFlowGraph graph, DominatorTree dominators);
}

// One depth-first search finds whether the graph is reducible, and a union-find over the blocks then finds its loops.
internal sealed class LoopNestForestBuilder : ILoopNestForestBuilder
{
    public LoopNestForest? Build(ControlFlowGraph graph, DominatorTree dominators)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(dominators);
        return Preorder(graph, dominators) is { } preorder ? Nests(graph, dominators, preorder) : null;
    }

    // The blocks in depth-first preorder from the entry, or null when an edge back to a block on the search's path goes
    // to a block that does not dominate its source: then the graph is irreducible, and a cycle can lack a header.
    private static int[]? Preorder(ControlFlowGraph graph, DominatorTree dominators)
    {
        var order = new int[graph.Blocks.Length];
        Array.Fill(order, -1);
        var onPath = new bool[graph.Blocks.Length];
        var next = 0;
        var pending = new Stack<(int Block, int Successor)>();
        order[graph.Entry.Index] = next++;
        onPath[graph.Entry.Index] = true;
        pending.Push((graph.Entry.Index, 0));
        while (pending.TryPop(out var frame))
        {
            var successors = graph.Successors[frame.Block];
            if (frame.Successor == successors.Length)
            {
                onPath[frame.Block] = false;
                continue;
            }
            pending.Push((frame.Block, frame.Successor + 1));
            var successor = successors[frame.Successor];
            if (onPath[successor] && !dominators.Dominates(successor, frame.Block)) return null;
            if (order[successor] >= 0) continue;
            order[successor] = next++;
            onPath[successor] = true;
            pending.Push((successor, 0));
        }
        return order;
    }

    // The loop nesting forest of a reducible graph, innermost loops first, with each block's innermost loop. A header is
    // the target of an edge from a block it dominates. Headers go in decreasing preorder, so a loop inside another comes
    // first; each walks back from the sources of its edges to blocks not yet in a loop, or to the headers of loops
    // already found, which a union-find stands for, and stops at its header. Each block is walked once, for its
    // innermost loop, and a header once more, for the loop around it.
    private static LoopNestForest Nests(ControlFlowGraph graph, DominatorTree dominators, int[] preorder)
    {
        var sources = new Dictionary<int, List<int>>();
        foreach (var block in graph.ReachableBlocks)
        {
            foreach (var successor in graph.Successors[block])
            {
                if (!dominators.Dominates(successor, block)) continue;
                if (!sources.TryGetValue(successor, out var list)) sources[successor] = list = [];
                list.Add(block);
            }
        }
        var representative = new int[graph.Blocks.Length];
        for (var block = 0; block < representative.Length; block++) representative[block] = block;
        int Find(int block)
        {
            var root = block;
            while (representative[root] != root) root = representative[root];
            while (representative[block] != root) (block, representative[block]) = (representative[block], root);
            return root;
        }
        var nests = ImmutableArray.CreateBuilder<LoopNest>();
        var byHeader = new Dictionary<int, LoopNest>();
        var innermost = new Dictionary<int, LoopNest>();
        var marked = new int[graph.Blocks.Length];
        foreach (var header in sources.Keys.OrderByDescending(header => preorder[header]))
        {
            var own = ImmutableArray.CreateBuilder<int>();
            var children = ImmutableArray.CreateBuilder<LoopNest>();
            var height = 1;
            own.Add(header);
            var pending = new Stack<int>();
            void Reach(int block)
            {
                var found = Find(block);
                if (found == header || marked[found] == header + 1) return;
                marked[found] = header + 1;
                pending.Push(found);
            }
            foreach (var source in sources[header]) Reach(source);
            while (pending.TryPop(out var member))
            {
                if (byHeader.TryGetValue(member, out var child))
                {
                    children.Add(child);
                    height = Math.Max(height, child.Height + 1);
                }
                else
                {
                    own.Add(member);
                }
                representative[member] = header;
                foreach (var predecessor in graph.Predecessors[member])
                {
                    if (preorder[predecessor] >= 0) Reach(predecessor);
                }
            }
            var nest = new LoopNest(header, own.ToImmutable(), children.ToImmutable(), height);
            foreach (var block in nest.Own) innermost[block] = nest;
            byHeader[header] = nest;
            nests.Add(nest);
        }
        return new(nests.ToImmutable(), innermost);
    }
}
