// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Ranges;

// A loop's header is the block of it the walk enters first, so the walk enters the rest from there, also where the loop has
// other ways in. Headers go from the last entered to the first, so a loop inside another comes first, and from then on its
// header stands for all of it (P. Havlak's loop nesting forest). An edge counts from the block on whose loops both its ends
// can lie (G. Ramalingam), so each is followed once however deep the loops are.
internal sealed class LoopHeaderFinder : ILoopHeaderFinder
{
    public IReadOnlyDictionary<int, int> Find(BlockWalk walk)
    {
        ArgumentNullException.ThrowIfNull(walk);
        var headers = new Dictionary<int, int>();
        if (walk.BackEdges.Count == 0) return headers;
        var returns = walk.BackEdges.ToLookup(static edge => edge.To, static edge => edge.From);
        var edges = walk.OtherEdges.ToLookup(static edge => edge.Shared);
        var standsFor = new Dictionary<int, int>();
        var sources = new Dictionary<int, List<int>>();
        var pending = new Stack<int>();
        foreach (var header in walk.Entered.Reverse())
        {
            foreach (var edge in edges[header])
            {
                var target = Outermost(standsFor, edge.To);
                if (!sources.TryGetValue(target, out var list)) sources[target] = list = [];
                list.Add(edge.From);
            }
            foreach (var source in returns[header]) pending.Push(source);
            while (pending.TryPop(out var source))
            {
                var member = Outermost(standsFor, source);
                if (member == header) continue;
                headers[member] = standsFor[member] = header;
                foreach (var next in sources.GetValueOrDefault(member, [])) pending.Push(next);
            }
        }
        return headers;
    }

    // The block that stands for the outermost loop found so far around a block, or the block itself.
    private static int Outermost(Dictionary<int, int> standsFor, int block)
    {
        var header = block;
        while (standsFor.TryGetValue(header, out var around)) header = around;
        while (block != header) (block, standsFor[block]) = (standsFor[block], header);
        return header;
    }
}
