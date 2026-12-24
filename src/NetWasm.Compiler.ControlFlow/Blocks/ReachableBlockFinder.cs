// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

// Blocks reachable from the entry through normal edges and the entries (handlers and
// filters) of the live protected regions around reached blocks. A live region
// conservatively activates all its entries, including cleanup handlers and both sides of
// a filter; a dead region does not create roots merely because its metadata remains.
internal sealed class ReachableBlockFinder : IReachableBlockFinder
{
    public ImmutableHashSet<int> Find(CilMethodBody body, CutBlocks cut, ImmutableArray<int>[] successors)
    {
        var (blocks, blockAtOffset) = cut;
        // A reached block brings the handlers and filters of the tries holding its start: through its innermost try
        // and that try's parents up to the first already brought (whose parents came with it), each try once. Tries
        // that overlap without nesting (invalid, which validation rejects) are tested at each block.
        var tries = body.ExceptionRegions
            .GroupBy(region => (Start: region.TryOffset, End: region.TryOffset + region.TryLength))
            .ToArray();
        var byStart = Enumerable.Range(0, blocks.Length).OrderBy(block => blocks[block].StartOffset).ToArray();
        var nesting = ProtectedRangeNesting.Build(
            [.. tries.Select(group => group.Key)],
            [.. byStart.Select(block => blocks[block].StartOffset)]);
        var innermost = new int[blocks.Length];
        if (nesting is not null)
        {
            for (var index = 0; index < byStart.Length; index++) innermost[byStart[index]] = nesting.Innermost[index];
        }
        var brought = new bool[tries.Length];
        var reached = new bool[blocks.Length];
        var pending = new Stack<int>();
        pending.Push(0);
        while (pending.TryPop(out var current))
        {
            if (reached[current])
            {
                continue;
            }
            reached[current] = true;
            foreach (var successor in successors[current])
            {
                pending.Push(successor);
            }
            if (nesting is not null)
            {
                for (var group = innermost[current]; group >= 0 && !brought[group]; group = nesting.Parents[group])
                {
                    brought[group] = true;
                    foreach (var region in tries[group])
                    {
                        pending.Push(blockAtOffset[region.HandlerOffset]);
                        if (region.FilterOffset is int filter)
                            pending.Push(blockAtOffset[filter]);
                    }
                }
                continue;
            }
            var start = blocks[current].StartOffset;
            foreach (var region in body.ExceptionRegions)
            {
                if (start < region.TryOffset || start >= region.TryOffset + region.TryLength)
                    continue;
                pending.Push(blockAtOffset[region.HandlerOffset]);
                if (region.FilterOffset is int filterOffset)
                    pending.Push(blockAtOffset[filterOffset]);
            }
        }
        if (!reached.AsSpan().Contains(false)) return EveryBlock.Of(reached.Length);
        var reachable = ImmutableHashSet.CreateBuilder<int>();
        for (var block = 0; block < reached.Length; block++)
        {
            if (reached[block]) reachable.Add(block);
        }
        return reachable.ToImmutable();
    }
}
