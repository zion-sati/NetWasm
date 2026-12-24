// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class BackEdgeFinder : IBackEdgeFinder
{
    // The edges by which a depth-first walk from the roots reaches a block again
    // while inside it: every cycle has one, so widening on them ends the analysis.
    public IReadOnlySet<(int From, int To)> Find(ControlFlowGraph graph, IEnumerable<int> roots)
    {
        var backEdges = new HashSet<(int From, int To)>();
        var finished = new HashSet<int>();
        var open = new HashSet<int>();
        foreach (var root in roots)
        {
            if (finished.Contains(root)) continue;
            var walk = new Stack<(int Block, int Next)>([(root, 0)]);
            open.Add(root);
            while (walk.TryPop(out var frame))
            {
                var successors = graph.Successors[frame.Block];
                if (frame.Next == successors.Length)
                {
                    open.Remove(frame.Block);
                    finished.Add(frame.Block);
                    continue;
                }
                walk.Push(frame with { Next = frame.Next + 1 });
                var successor = successors[frame.Next];
                if (open.Contains(successor))
                {
                    backEdges.Add((frame.Block, successor));
                }
                else if (!finished.Contains(successor))
                {
                    open.Add(successor);
                    walk.Push((successor, 0));
                }
            }
        }
        return backEdges;
    }
}
