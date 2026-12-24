// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The groups' tries as a tree by containment (valid IL nests them), the innermost try around each block's start,
// and jump pointers up the tree: the innermost try around two offsets is a climb of logarithmic length.
internal sealed class TryTree(IReadOnlyList<NestedFlowGroup> groups, int[] innermost, int[][] up)
{
    private readonly IReadOnlyList<NestedFlowGroup> _groups = groups;
    private readonly int[] _innermost = innermost;
    private readonly int[][] _up = up;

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
}
