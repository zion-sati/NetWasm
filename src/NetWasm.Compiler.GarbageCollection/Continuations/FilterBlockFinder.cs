// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal sealed class FilterBlockFinder : IFilterBlockFinder
{
    public IReadOnlyList<IReadOnlyList<BasicBlock>> Find(
        ImmutableArray<CilExceptionRegion> regions, IReadOnlyList<BasicBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var found = new List<BasicBlock>[regions.Length];
        var byStart = blocks.OrderBy(block => block.StartOffset).ToArray();
        for (var index = 0; index < regions.Length; index++)
        {
            found[index] = [];
            if (regions[index].FilterOffset is not { } filter) continue;
            var low = 0;
            var high = byStart.Length;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (byStart[middle].StartOffset < filter) low = middle + 1;
                else high = middle;
            }
            for (var position = low; position < byStart.Length && byStart[position].StartOffset < regions[index].HandlerOffset;
                 position++)
            {
                found[index].Add(byStart[position]);
            }
        }
        // In the order the blocks are given.
        var order = blocks.Select((block, position) => (block.Index, position)).ToDictionary(pair => pair.Index, pair => pair.position);
        foreach (var list in found) list.Sort((left, right) => order[left.Index].CompareTo(order[right.Index]));
        return found;
    }
}
