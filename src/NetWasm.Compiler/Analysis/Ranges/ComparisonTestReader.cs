// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class ComparisonTestReader : IComparisonTestReader
{
    // What the result of a signed comparison or an equality of the two values on top says of them. A comparison's
    // result tested against zero is the comparison's opposite.
    public ComparisonTest? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack)
    {
        if (stack.Count < 2) return null;
        var (left, right) = (stack[^2] with { Test = null }, stack[^1] with { Test = null });
        return operation switch
        {
            // Validated IL compares a comparison's int32 result only with an int32, whose range is known.
            CilOperation.CompareEqual when stack[^2].Test is { } inner && right.Range.Equals(new IntegerRange(0, 0)) =>
                inner with { Relation = RangeComparisons.Opposite(inner.Relation) },
            CilOperation.CompareEqual => new(RangeComparison.Equal, left, right),
            CilOperation.CompareLessThanSigned => new(RangeComparison.Less, left, right),
            CilOperation.CompareGreaterThanSigned => new(RangeComparison.Greater, left, right),
            _ => null,
        };
    }
}
