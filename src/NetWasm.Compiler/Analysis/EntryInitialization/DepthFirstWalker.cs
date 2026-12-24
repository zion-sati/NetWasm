// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal sealed class DepthFirstWalker : IDepthFirstWalker
{
    public DepthFirstWalk Walk(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var retreating = new HashSet<(int From, int To)>();
        var postorder = new List<int>();
        var onPath = new HashSet<int>();
        var seen = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, int Next)>();
        pending.Push((graph.Entry.Index, 0));
        onPath.Add(graph.Entry.Index);
        while (pending.TryPop(out var at))
        {
            var successors = graph.Successors[at.Block];
            if (at.Next == successors.Length)
            {
                onPath.Remove(at.Block);
                postorder.Add(at.Block);
                continue;
            }
            pending.Push((at.Block, at.Next + 1));
            var successor = successors[at.Next];
            if (onPath.Contains(successor)) retreating.Add((at.Block, successor));
            else if (seen.Add(successor))
            {
                onPath.Add(successor);
                pending.Push((successor, 0));
            }
        }
        return new(retreating, postorder);
    }
}
