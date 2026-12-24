// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// The method's entry, each handler's first block and each filter's, which no edge enters, begin with none, as control
// enters a handler from wherever its protected block throws or leaves. A leave's edge skips the finally handlers it runs,
// so their edges (FinallyPredecessors) count too: no bound reaches past a finally, which may store either slot.
internal sealed class ArrayIndexBoundSolver(IStoredSlotReader stores) : IArrayIndexBoundSolver
{
    private readonly IStoredSlotReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Solve(
        ControlFlowGraph graph,
        IReadOnlyDictionary<int, ArrayIndexGuard> guards)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(guards);
        var reachable = graph.ReachableBlocks;
        var kills = new Dictionary<int, HashSet<Slot>>();
        foreach (var block in graph.Blocks.Where(block => reachable.Contains(block.Index)))
        {
            var stored = block.Instructions.Select(_stores.Read).OfType<Slot>().ToHashSet();
            if (stored.Count != 0) kills[block.Index] = stored;
        }
        var roots = new HashSet<int> { graph.Entry.Index };
        foreach (var region in graph.MethodBody.ExceptionRegions)
        {
            roots.Add(graph.GetBlockAtOffset(region.HandlerOffset).Index);
            // A filter's first block is a root even when a branch within the filter also enters it.
            if (region.FilterOffset is int filter) roots.Add(graph.GetBlockAtOffset(filter).Index);
        }
        // null stands for every bound, where the greatest solution starts; a root holds none.
        var entries = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>?>();
        foreach (var block in reachable) entries[block] = roots.Contains(block) ? [] : null;
        var order = reachable.Order().ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var block in order)
            {
                if (roots.Contains(block)) continue;
                ImmutableHashSet<ArrayIndexBound>? meet = null;
                foreach (var predecessor in graph.Predecessors[block].Concat(graph.FinallyPredecessors[block]))
                {
                    if (!reachable.Contains(predecessor)) continue;
                    if (entries[predecessor] is not { } holding) continue;
                    var exit = kills.TryGetValue(predecessor, out var stored)
                        ? holding.Except(holding.Where(bound => stored.Contains(bound.Array) || stored.Contains(bound.Index)))
                        : holding;
                    if (guards.TryGetValue(predecessor, out var guard) && guard.Successor == block) exit = exit.Add(guard.Bound);
                    meet = meet is null ? exit : meet.Intersect(exit);
                }
                if (meet is null || entries[block] is { } previous && previous.SetEquals(meet)) continue;
                entries[block] = meet;
                changed = true;
            }
        }
        // Reaching starts only at the roots and follows only these edges, so every other reached block has a reached
        // predecessor, and by induction from the roots each has a solution by now.
        return entries.ToDictionary(static entry => entry.Key, static entry => entry.Value!);
    }
}
