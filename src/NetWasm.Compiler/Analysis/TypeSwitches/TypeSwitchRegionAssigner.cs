// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// Each block's innermost region, numbered from 1 (0 for none): one walk of the dominator tree from each root. The work is
// linear in the blocks.
internal sealed class TypeSwitchRegionAssigner : ITypeSwitchRegionAssigner
{
    public int[] Assign(ControlFlowGraph graph, DominatorTree tree, IReadOnlyDictionary<int, int> guarded)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(guarded);
        var regions = new int[graph.Blocks.Length];
        var children = new List<int>?[graph.Blocks.Length];
        var stack = new Stack<(int Block, int Region)>();
        foreach (var block in graph.ReachableBlocks.Order())
        {
            if (tree.ImmediateDominator(block) is int parent) (children[parent] ??= []).Add(block);
            else stack.Push((block, 0));
        }
        while (stack.TryPop(out var item))
        {
            var region = guarded.TryGetValue(item.Block, out var site) ? site + 1 : item.Region;
            regions[item.Block] = region;
            if (children[item.Block] is { } below)
            {
                foreach (var child in below) stack.Push((child, region));
            }
        }
        return regions;
    }
}
