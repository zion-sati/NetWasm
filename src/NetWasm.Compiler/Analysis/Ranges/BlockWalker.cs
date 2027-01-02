// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class BlockWalker : IBlockWalker
{
    public BlockWalk Walk(ControlFlowGraph graph, IEnumerable<int> roots)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(roots);
        var entered = ImmutableArray.CreateBuilder<int>();
        var left = ImmutableArray.CreateBuilder<int>();
        var backEdges = new HashSet<(int From, int To)>();
        var otherEdges = new List<WalkedEdge>();
        // Each block's place in the order of entering, or -1.
        var places = new int[graph.Blocks.Length];
        Array.Fill(places, -1);
        var open = new bool[graph.Blocks.Length];
        // The places of the open blocks, each entered from the one before it.
        var path = new List<int>();
        var pending = new Stack<(int Block, int Edge)>();
        foreach (var root in roots)
        {
            if (places[root] < 0) pending.Push((root, 0));
            while (pending.TryPop(out var step))
            {
                var (block, edge) = step;
                if (edge == 0)
                {
                    places[block] = entered.Count;
                    path.Add(entered.Count);
                    entered.Add(block);
                    open[block] = true;
                }
                var successors = graph.Successors[block];
                if (edge == successors.Length)
                {
                    path.RemoveAt(path.Count - 1);
                    open[block] = false;
                    left.Add(block);
                    continue;
                }
                pending.Push((block, edge + 1));
                var successor = successors[edge];
                if (places[successor] < 0)
                {
                    otherEdges.Add(new(block, successor, block));
                    pending.Push((successor, 0));
                }
                else if (open[successor])
                {
                    backEdges.Add((block, successor));
                }
                else
                {
                    // The path to a block already left goes through the open blocks entered before it.
                    var shared = ~path.BinarySearch(places[successor]) - 1;
                    if (shared >= 0) otherEdges.Add(new(block, successor, entered[path[shared]]));
                }
            }
        }
        return new(entered.ToImmutable(), left.ToImmutable(), backEdges, otherEdges);
    }
}
