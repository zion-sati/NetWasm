// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Ranges;

// Follows comparisons with a sign. One without a sign narrows nothing here; UnsignedBranchNarrower reads those.
internal sealed class BranchNarrower : IBranchNarrower
{
    // Narrows the compared slots to what the edge's comparison allows; false when no values allow it.
    public bool Narrow(RangeSlotsBuilder slots, RangeValue[] compared, RangeComparison relation)
    {
        if (relation >= RangeComparison.LessUnsigned || compared.Any(static value => value.Range is null)) return true;
        var a = compared[0].Range!.Value;
        // A branch on one value compares it with zero.
        var b = compared.Length == 2 ? compared[1].Range!.Value : new IntegerRange(0, 0);
        IntegerRange? left = a, right = b;
        switch (relation)
        {
            case RangeComparison.Equal:
                left = right = a.Intersect(b);
                break;
            case RangeComparison.NotEqual:
                left = b.Low == b.High ? Without(a, b.Low) : a;
                right = a.Low == a.High ? Without(b, a.Low) : b;
                break;
            case RangeComparison.Less:
                (left, right) = (Below(a, b.High - 1), Above(b, a.Low + 1));
                break;
            case RangeComparison.LessOrEqual:
                (left, right) = (Below(a, b.High), Above(b, a.Low));
                break;
            case RangeComparison.Greater:
                (left, right) = (Above(a, b.Low + 1), Below(b, a.High - 1));
                break;
            case RangeComparison.GreaterOrEqual:
                (left, right) = (Above(a, b.Low), Below(b, a.High));
                break;
        }
        if (left is not { } narrowedLeft || right is not { } narrowedRight) return false;
        return Assign(slots, compared[0], narrowedLeft) &&
            (compared.Length == 1 || Assign(slots, compared[1], narrowedRight));
    }

    private static IntegerRange? Below(IntegerRange range, Int128 high) => range.Intersect(new(range.Low, high));

    private static IntegerRange? Above(IntegerRange range, Int128 low) => range.Intersect(new(low, range.High));

    // The range without one value, which only an end can lose.
    private static IntegerRange? Without(IntegerRange range, Int128 value) =>
        range.Low == value ? Above(range, value + 1) : range.High == value ? Below(range, value - 1) : range;

    // The slot the value came from, and the one it is a sum of.
    private static bool Assign(RangeSlotsBuilder slots, RangeValue value, IntegerRange range) =>
        Assign(slots, value.Slot, range) && (value.Sum is not { } sum || AssignAdded(slots, sum, range));

    // A slot that holds a sum narrows the one it is a sum of.
    private static bool Assign(RangeSlotsBuilder slots, int slot, IntegerRange range)
    {
        if (slot < 0 || slots[slot] is not { } current) return true;
        slots[slot] = current.Intersect(range);
        return slots[slot] is { } narrowed && (slots.Sums[slot] is not { } sum || AssignAdded(slots, sum, narrowed));
    }

    private static bool AssignAdded(RangeSlotsBuilder slots, SlotSum sum, IntegerRange range) =>
        Assign(slots, sum.Slot, new(range.Low - sum.Added, range.High - sum.Added));
}
