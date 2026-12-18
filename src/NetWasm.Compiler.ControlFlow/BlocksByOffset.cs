// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>
/// A graph's blocks found by their start offsets, by binary search: over the blocks themselves when they are in offset
/// order, as built blocks are, or else over their indexes sorted by offset. Two blocks never start at one offset.
/// </summary>
internal readonly struct BlocksByOffset
{
    private readonly ImmutableArray<BasicBlock> _blocks;
    // The blocks' indexes by start offset, or null when the blocks are in that order already.
    private readonly int[]? _order;

    internal BlocksByOffset(ImmutableArray<BasicBlock> blocks)
    {
        _blocks = blocks;
        for (var index = 1; index < blocks.Length; index++)
        {
            if (blocks[index - 1].StartOffset < blocks[index].StartOffset) continue;
            var order = new int[blocks.Length];
            for (var block = 0; block < order.Length; block++) order[block] = block;
            Array.Sort(order, (left, right) => blocks[left].StartOffset.CompareTo(blocks[right].StartOffset));
            for (var at = 1; at < order.Length; at++)
            {
                if (blocks[order[at - 1]].StartOffset == blocks[order[at]].StartOffset)
                    throw new ArgumentException($"two blocks start at offset {blocks[order[at]].StartOffset}", nameof(blocks));
            }
            _order = order;
            break;
        }
    }

    internal BasicBlock this[int offset] =>
        TryGet(offset, out var block) ? block : throw new KeyNotFoundException($"no block starts at offset {offset}");

    internal bool TryGet(int offset, out BasicBlock block)
    {
        var low = 0;
        var high = _blocks.Length - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) >> 1);
            var candidate = _blocks[_order is null ? middle : _order[middle]];
            if (candidate.StartOffset == offset)
            {
                block = candidate;
                return true;
            }
            if (candidate.StartOffset < offset) low = middle + 1;
            else high = middle - 1;
        }
        block = null!;
        return false;
    }
}
