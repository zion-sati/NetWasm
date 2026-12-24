// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class ReversePostorderPlacer : IReversePostorderPlacer
{
    public int[] Place(ControlFlowGraph graph, IReadOnlyList<int> roots)
    {
        var visited = new bool[graph.Blocks.Length];
        var postorder = new List<int>();
        var pending = new Stack<(int Block, int Next)>();
        foreach (var root in roots)
        {
            pending.Push((root, -1));
            while (pending.TryPop(out var top))
            {
                var (block, next) = top;
                if (next < 0)
                {
                    if (visited[block]) continue;
                    visited[block] = true;
                    next = 0;
                }
                var successors = graph.Successors[block];
                if (next < successors.Length)
                {
                    pending.Push((block, next + 1));
                    pending.Push((successors[next], -1));
                    continue;
                }
                postorder.Add(block);
            }
        }
        var places = new int[graph.Blocks.Length];
        for (var index = 0; index < postorder.Count; index++) places[postorder[index]] = postorder.Count - 1 - index;
        return places;
    }
}
