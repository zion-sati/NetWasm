// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class TryTreeBuilder : ITryTreeBuilder
{
    public TryTree Build(IReadOnlyList<NestedFlowGroup> groups, ControlFlowGraph graph)
    {
        // Outer tries first where two start together, so a stack holds the tries open at an offset, innermost on top.
        var order = Enumerable.Range(0, groups.Count)
            .OrderBy(index => groups[index].Source.TryOffset)
            .ThenByDescending(index => groups[index].Source.TryLength)
            .ToArray();
        var parent = new int[groups.Count];
        var innermost = new int[graph.Blocks.Max(block => block.Index) + 1];
        Array.Fill(innermost, -1);
        var open = new Stack<int>();
        var next = 0;
        foreach (var block in graph.Blocks.OrderBy(block => block.StartOffset))
        {
            var offset = block.StartOffset;
            while (next < order.Length && groups[order[next]].Source.TryOffset <= offset)
            {
                var group = order[next++];
                Close(open, groups, groups[group].Source.TryOffset);
                parent[group] = open.Count == 0 ? -1 : open.Peek();
                open.Push(group);
            }
            Close(open, groups, offset);
            innermost[block.Index] = open.Count == 0 ? -1 : open.Peek();
        }
        // Every try starts a block (the graph puts a boundary at each region's start), so every group has opened.
        var levels = 1;
        while ((1 << levels) < groups.Count) levels++;
        var up = new int[levels][];
        up[0] = parent;
        for (var level = 1; level < levels; level++)
        {
            var below = up[level - 1];
            up[level] = new int[groups.Count];
            for (var group = 0; group < groups.Count; group++)
            {
                up[level][group] = below[group] < 0 ? -1 : below[below[group]];
            }
        }
        return new(groups, innermost, up);
    }

    private static void Close(Stack<int> open, IReadOnlyList<NestedFlowGroup> groups, int offset)
    {
        while (open.Count > 0 && groups[open.Peek()].Source.TryEnd <= offset) open.Pop();
    }
}
