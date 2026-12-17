// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Each edge once. A group's parts are runs of its protected code that its nested groups' tries start, so two offsets
// lie in different parts of a group only when one of its nested groups starts between them. An edge can therefore
// cross parts only in the innermost group whose try holds both its ends: in every group around that one, both ends lie
// in the one nested group that leads to it. Reading every block of every group's try instead cost each group the
// blocks of all the groups inside it, the square of the nesting depth.
internal sealed class NestedFlowClassifier : INestedFlowClassifier
{
    public IReadOnlySet<ExceptionGroupSource> Classify(
        ControlFlowStructuringState state,
        IReadOnlyList<NestedFlowGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(groups);
        var found = new HashSet<ExceptionGroupSource>();
        if (groups.Count == 0)
        {
            return found;
        }
        var partStarts = new int[groups.Count][];
        for (var index = 0; index < groups.Count; index++)
        {
            var group = groups[index];
            partStarts[index] = [group.Source.TryOffset, .. group.ProtectedChildren.Select(child => child.TryOffset)];
            // ExceptionGroupStructurer gives each group's children in try order, each starting within the group's try.
            for (var part = 1; part < partStarts[index].Length; part++)
            {
                if (partStarts[index][part - 1] > partStarts[index][part])
                {
                    throw new InvalidOperationException("A protected block's nested groups come in try order.");
                }
            }
        }
        var tries = TryTree.Create(groups, state.Graph);
        foreach (var block in state.Graph.Blocks)
        {
            var from = block.StartOffset;
            foreach (var successor in state.Graph.Successors[block.Index])
            {
                var to = state.Graph.GetBlock(successor).StartOffset;
                var holder = tries.InnermostHolding(block.Index, to);
                if (holder < 0 || partStarts[holder].Length == 1 || found.Contains(groups[holder].Source))
                {
                    continue;
                }
                if (Crosses(partStarts[holder], from, to))
                {
                    found.Add(groups[holder].Source);
                }
            }
        }
        return found;
    }

    // Whether a transfer between two offsets of a group's protected code leaves its part other than by advancing to
    // the next part at its entry. A valid protected transfer can only advance to the next nested try part at its entry
    // block; a later continuation can still return to an earlier part and require dynamic nesting.
    private static bool Crosses(int[] partStarts, int from, int to)
    {
        var fromPart = FindPart(partStarts, from);
        var toPart = FindPart(partStarts, to);
        return fromPart != toPart && !(toPart == fromPart + 1 && to == partStarts[toPart]);
    }

    // The last part that starts at or before the offset, by binary search over the parts' starts in offset order.
    private static int FindPart(int[] partStarts, int offset)
    {
        var low = 1;
        var high = partStarts.Length;
        while (low < high)
        {
            var middle = low + ((high - low) >> 1);
            if (partStarts[middle] <= offset) low = middle + 1;
            else high = middle;
        }
        return low - 1;
    }

    // The groups' tries as a tree by containment (valid IL nests them), the innermost try around each block's start,
    // and jump pointers up the tree: the innermost try around two offsets is a climb of logarithmic length.
    private sealed class TryTree
    {
        private readonly IReadOnlyList<NestedFlowGroup> _groups;
        private readonly int[] _innermost;
        private readonly int[][] _up;

        private TryTree(IReadOnlyList<NestedFlowGroup> groups, int[] innermost, int[][] up)
        {
            _groups = groups;
            _innermost = innermost;
            _up = up;
        }

        internal static TryTree Create(IReadOnlyList<NestedFlowGroup> groups, ControlFlowGraph graph)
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
            for (; next < order.Length; next++)
            {
                var group = order[next];
                Close(open, groups, groups[group].Source.TryOffset);
                parent[group] = open.Count == 0 ? -1 : open.Peek();
                open.Push(group);
            }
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

        // The innermost group whose try holds the start of block from and the offset to, or -1.
        internal int InnermostHolding(int from, int to)
        {
            var group = _innermost[from];
            if (group < 0 || Holds(group, to))
            {
                return group;
            }
            // Each try around the block holds the next one in, so whether one holds the offset changes once going out.
            for (var level = _up.Length - 1; level >= 0; level--)
            {
                var ancestor = _up[level][group];
                if (ancestor >= 0 && !Holds(ancestor, to)) group = ancestor;
            }
            return _up[0][group];
        }

        private bool Holds(int group, int offset) =>
            _groups[group].Source.TryOffset <= offset && offset < _groups[group].Source.TryEnd;

        private static void Close(Stack<int> open, IReadOnlyList<NestedFlowGroup> groups, int offset)
        {
            while (open.Count > 0 && groups[open.Peek()].Source.TryEnd <= offset) open.Pop();
        }
    }
}
