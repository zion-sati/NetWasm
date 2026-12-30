// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Ranges;

// Without a sign a negative value lies above every other, so what is below a value that is not negative isn't either, and the two
// compare as they do with a sign. Where the greater of the two may be negative, the comparison says nothing of ranges.
internal sealed class UnsignedBranchNarrower(IBranchNarrower signed) : IBranchNarrower
{
    private static readonly IntegerRange NotNegative = new(0, long.MaxValue);

    private readonly IBranchNarrower _signed = signed ?? throw new ArgumentNullException(nameof(signed));

    public bool Narrow(RangeSlotsBuilder slots, RangeValue[] compared, RangeComparison relation)
    {
        ArgumentNullException.ThrowIfNull(compared);
        (int Lower, RangeComparison Signed)? read = relation switch
        {
            RangeComparison.LessUnsigned => (0, RangeComparison.Less),
            RangeComparison.LessOrEqualUnsigned => (0, RangeComparison.LessOrEqual),
            RangeComparison.GreaterUnsigned => (1, RangeComparison.Greater),
            RangeComparison.GreaterOrEqualUnsigned => (1, RangeComparison.GreaterOrEqual),
            _ => null,
        };
        if (read is not var (lower, signed) || !(compared[1 - lower].Range?.Low >= 0) || compared[lower].Range is not { } range)
        {
            return _signed.Narrow(slots, compared, relation);
        }
        if (range.Intersect(NotNegative) is not { } below) return false;
        RangeValue[] known = [.. compared];
        known[lower] = compared[lower] with { Range = below };
        return _signed.Narrow(slots, known, signed);
    }
}
