// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis;

// The blocks some of a set of blocks strictly dominate, as ranges of a dominator tree walk's positions: each block's
// subtree less the block itself. Subtrees are nested or apart, so a range inside another is dropped and the rest are
// sorted and apart: whether a block is among them is one binary search, however many blocks the set has. A leaf's range
// is empty: it contains nothing, and starting past its own block's position it never hides a later range. Every block
// given or asked about is one the walk covers.
internal sealed class StrictlyDominatedBlocks
{
    private readonly DominatorTreeWalk _walk;
    private readonly int[] _lows;
    private readonly int[] _highs;

    private StrictlyDominatedBlocks(DominatorTreeWalk walk, int[] lows, int[] highs) => (_walk, _lows, _highs) = (walk, lows, highs);

    internal static StrictlyDominatedBlocks Of(DominatorTreeWalk walk, IEnumerable<int> blocks)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(blocks);
        var lows = new List<int>();
        var highs = new List<int>();
        foreach (var (low, high) in blocks.Select(walk.Below).OrderBy(static range => range.Low))
        {
            if (highs.Count != 0 && low < highs[^1]) continue;
            lows.Add(low);
            highs.Add(high);
        }
        return new(walk, [.. lows], [.. highs]);
    }

    internal bool Contains(int block)
    {
        var position = _walk.Position(block);
        var at = Array.BinarySearch(_lows, position);
        if (at < 0) at = ~at - 1;
        return at >= 0 && position < _highs[at];
    }
}
