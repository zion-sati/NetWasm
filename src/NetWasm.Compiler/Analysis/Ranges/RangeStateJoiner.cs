// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class RangeStateJoiner : IRangeStateJoiner
{
    public RangeState Join(RangeState previous, RangeState next, IntegerRange?[] bounds, ImmutableArray<CliValueKind> kinds,
        RangeWidening widening)
    {
        // The bounds the slots' ranges have on either side, which a growing bound may stop at.
        IReadOnlyList<Int128> thresholds = widening == RangeWidening.Thresholds ? [.. previous.Slots.Ends, .. next.Slots.Ends] : [];
        var slots = previous.Slots.Join(next.Slots, (slot, old, incoming) => Merge(old, incoming, bounds[slot], widening, thresholds));
        var stack = previous.Stack.Select((value, index) => new RangeValue(
                Merge(value.Range, next.Stack[index].Range, IntegerRange.Of(kinds[index]), widening, thresholds),
                value.Slot == next.Stack[index].Slot ? value.Slot : -1))
            .ToImmutableList();
        return new(slots, stack) { Sums = previous.Sums.Common(next.Sums) };
    }

    // The union of two ranges; widening sends each bound that grew to the
    // nearest threshold beyond it, or to its type's limit. A value has a range
    // when it is an integer, and paths that meet agree on their types; a native
    // integer has one only as an array's length, so it keeps one only where all do.
    private static IntegerRange? Merge(IntegerRange? previous, IntegerRange? next, IntegerRange? limits, RangeWidening widening,
        IReadOnlyList<Int128> thresholds)
    {
        if (previous is not { } old || next is not { } incoming) return null;
        var union = old.Union(incoming);
        if (widening == RangeWidening.None || limits is not { } limit) return union;
        var low = union.Low >= old.Low ? union.Low
            : thresholds.Where(threshold => threshold < union.Low && threshold >= limit.Low).DefaultIfEmpty(limit.Low).Max();
        var high = union.High <= old.High ? union.High
            : thresholds.Where(threshold => threshold > union.High && threshold <= limit.High).DefaultIfEmpty(limit.High).Min();
        return new(low, high);
    }
}
