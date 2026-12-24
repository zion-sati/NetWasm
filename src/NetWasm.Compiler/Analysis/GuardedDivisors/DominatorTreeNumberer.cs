// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

internal sealed class DominatorTreeNumberer : IDominatorTreeNumberer
{
    public DominatorNumbering Number(ControlFlowGraph graph, DominatorTree tree)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(tree);
        var children = new Dictionary<int, List<int>>();
        var roots = new List<int>();
        foreach (var block in graph.ReachableBlocks.Order())
        {
            if (tree.ImmediateDominator(block) is int parent)
            {
                if (!children.TryGetValue(parent, out var list)) children[parent] = list = [];
                list.Add(block);
            }
            else
            {
                roots.Add(block);
            }
        }
        var enter = new Dictionary<int, int>();
        var exit = new Dictionary<int, int>();
        var walk = new Stack<(int Block, bool Leaving)>();
        foreach (var root in roots)
        {
            walk.Push((root, false));
            while (walk.TryPop(out var step))
            {
                if (step.Leaving)
                {
                    exit[step.Block] = enter.Count - 1;
                    continue;
                }
                enter[step.Block] = enter.Count;
                walk.Push((step.Block, true));
                if (children.TryGetValue(step.Block, out var next))
                {
                    foreach (var child in next) walk.Push((child, false));
                }
            }
        }
        return new(roots, children, enter, exit);
    }
}
