// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis;

// The dominator tree's children by block and each block's position in a walk of it, with the number of blocks below
// it, so whether a block strictly dominates any of a sorted set of positions is one binary search.
internal sealed class DominatorTreeWalk
{
    private readonly Dictionary<int, List<int>> _children = [];
    private readonly Dictionary<int, int> _position = [];
    private readonly Dictionary<int, int> _size = [];

    internal List<int> Roots { get; } = [];

    internal static DominatorTreeWalk Of(ControlFlowGraph graph, DominatorTree dominators)
    {
        var tree = new DominatorTreeWalk();
        foreach (var block in graph.Blocks.Select(static block => block.Index).Where(dominators.Contains))
        {
            if (dominators.ImmediateDominator(block) is { } parent)
            {
                if (!tree._children.TryGetValue(parent, out var children)) tree._children[parent] = children = [];
                children.Add(block);
            }
            else
            {
                tree.Roots.Add(block);
            }
        }
        var walk = new Stack<(int Block, bool Done)>();
        foreach (var root in tree.Roots) walk.Push((root, false));
        var next = 0;
        while (walk.TryPop(out var entry))
        {
            if (entry.Done)
            {
                tree._size[entry.Block] = next - tree._position[entry.Block];
                continue;
            }
            tree._position[entry.Block] = next++;
            walk.Push((entry.Block, true));
            foreach (var child in tree.Children(entry.Block)) walk.Push((child, false));
        }
        return tree;
    }

    internal bool Covers(int block) => _position.ContainsKey(block);

    internal int Position(int block) => _position[block];

    internal List<int> Children(int block) => _children.TryGetValue(block, out var children) ? children : [];

    // The positions of the blocks the block strictly dominates: its subtree's, itself excluded, from Low to before High.
    internal (int Low, int High) Below(int block) => (_position[block] + 1, _position[block] + _size[block]);

    // Whether a position in the block's subtree, the block itself excluded, is among the sorted positions.
    internal bool StrictlyDominatesAny(int block, int[] positions)
    {
        var (low, high) = Below(block);
        var at = Array.BinarySearch(positions, low);
        if (at < 0) at = ~at;
        return at < positions.Length && positions[at] < high;
    }
}
