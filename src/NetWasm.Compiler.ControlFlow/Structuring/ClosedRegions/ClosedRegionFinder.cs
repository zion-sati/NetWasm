// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// A region is closed when it is entered only through its start from the entries, every block of it is allowed and not
// reserved, and every edge out of it goes to the join or to a terminal. Its blocks are its own, so it overlaps no other
// region. Starting at the join or at a terminal, it is that transfer alone.
internal sealed class ClosedRegionFinder(IReservedBlockClassifier reserved) : IClosedRegionFinder
{
    private readonly IReservedBlockClassifier _reserved = reserved ?? throw new ArgumentNullException(nameof(reserved));

    public ClosedRegion? Find(ControlFlowStructuringState state, int start, IReadOnlySet<int> entries, RegionBounds bounds)
    {
        if (start == bounds.Join)
        {
            return new(true, new HashSet<int>());
        }
        if (bounds.Terminals.Contains(start))
        {
            return new(false, new HashSet<int>());
        }
        var region = new HashSet<int> { start };
        var pending = new Stack<int>();
        pending.Push(start);
        var reachesJoin = false;
        while (pending.TryPop(out var node))
        {
            if (!bounds.Allowed.Contains(node) || _reserved.IsReserved(state, node, bounds.Terminals))
            {
                return null;
            }
            foreach (var successor in state.Graph.Successors[node])
            {
                if (successor == bounds.Join)
                {
                    reachesJoin = true;
                }
                else if (!bounds.Terminals.Contains(successor) && region.Add(successor))
                {
                    pending.Push(successor);
                }
            }
        }
        // Every block's predecessors are the entries or blocks of the region.
        foreach (var node in region)
        {
            foreach (var predecessor in state.Graph.Predecessors[node])
            {
                if (!entries.Contains(predecessor) && !region.Contains(predecessor))
                {
                    return null;
                }
            }
        }
        return new(reachesJoin, region);
    }
}
