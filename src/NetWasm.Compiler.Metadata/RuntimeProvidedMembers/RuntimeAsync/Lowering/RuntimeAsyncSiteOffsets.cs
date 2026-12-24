// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The await offsets, in order, and how many lie in a range of them.
internal static class RuntimeAsyncSiteOffsets
{
    // In order: the awaits are collected in instruction order.
    public static int[] Of(ImmutableArray<RuntimeAsyncSite> sites) => [.. sites.Select(site => site.Offset)];

    // How many awaits lie in [start, end).
    public static int Count(int[] offsets, int start, int end) => LowerBound(offsets, end) - LowerBound(offsets, start);

    public static bool Any(int[] offsets, int start, int end) => Count(offsets, start, end) > 0;

    private static int LowerBound(int[] values, int value)
    {
        var low = 0;
        var high = values.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (values[middle] < value) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
