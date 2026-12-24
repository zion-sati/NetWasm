// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ExceptionGroupSourceReader : IExceptionGroupSourceReader
{
    public ExceptionGroupSource[] Read(ControlFlowGraph graph, ImmutableArray<CilExceptionRegion> regions)
    {
        // The reachable blocks' starts, in order: whether a try holds one is a binary search.
        var reachableStarts = graph.Blocks
            .Where(block => graph.ReachableBlocks.Contains(block.Index))
            .Select(block => block.StartOffset)
            .Order()
            .ToArray();
        return
        [
            .. regions
                .Where(region => HoldsReachableBlock(reachableStarts, region.TryOffset, region.TryOffset + region.TryLength))
                .GroupBy(region => (region.TryOffset, region.TryLength))
                .Select(group => new ExceptionGroupSource(group.Key.TryOffset, group.Key.TryLength, [.. group])),
        ];
    }

    private static bool HoldsReachableBlock(int[] starts, int start, int end)
    {
        var low = 0;
        var high = starts.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (starts[middle] < start) low = middle + 1;
            else high = middle;
        }
        return low < starts.Length && starts[low] < end;
    }
}
