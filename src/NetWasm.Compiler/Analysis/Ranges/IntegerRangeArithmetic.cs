// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal static class IntegerRangeArithmetic
{
    // The exact range of a sum, difference or product, before it wraps or throws.
    public static IntegerRange? Exact(CilOperation operation, IntegerRange a, IntegerRange b) => operation switch
    {
        CilOperation.Add or CilOperation.AddChecked or CilOperation.AddCheckedUnsigned => new(a.Low + b.Low, a.High + b.High),
        CilOperation.Subtract or CilOperation.SubtractChecked or CilOperation.SubtractCheckedUnsigned =>
            new(a.Low - b.High, a.High - b.Low),
        CilOperation.Multiply or CilOperation.MultiplyChecked or CilOperation.MultiplyCheckedUnsigned =>
            Corners(a, b, static (x, y) => x * y),
        _ => null,
    };

    // The values an integer conversion's target holds.
    public static IntegerRange Target(CilOperand.NumericConversion conversion) => conversion.DestinationUnsigned
        ? new(0, (Int128.One << conversion.BitWidth) - 1)
        : new(-(Int128.One << (conversion.BitWidth - 1)), (Int128.One << (conversion.BitWidth - 1)) - 1);

    private static IntegerRange Corners(IntegerRange a, IntegerRange b, Func<Int128, Int128, Int128> operation)
    {
        Int128[] values = [operation(a.Low, b.Low), operation(a.Low, b.High), operation(a.High, b.Low), operation(a.High, b.High)];
        return new(values.Min(), values.Max());
    }

    // A quotient truncates toward zero, so over each sign of divisor it is
    // monotonic in both operands and its extremes are at the corners. A divisor
    // of only zero always throws, and what it pushes is never read.
    public static IntegerRange? Quotient(IntegerRange a, IntegerRange b) => Divisors(b)
        .Select(divisors => Corners(a, divisors, static (x, y) => x / y))
        .Aggregate((IntegerRange?)null, static (union, range) => union?.Union(range) ?? range);

    // A remainder is smaller than its divisor and has its dividend's sign.
    public static IntegerRange? Remainder(IntegerRange a, IntegerRange b)
    {
        if (!Divisors(b).Any()) return null;
        var magnitude = Int128.Max(Int128.Abs(b.Low), Int128.Abs(b.High)) - 1;
        return new(Int128.Max(Int128.Min(a.Low, 0), -magnitude), Int128.Min(Int128.Max(a.High, 0), magnitude));
    }

    // The divisor's negative and positive parts, without zero.
    private static IEnumerable<IntegerRange> Divisors(IntegerRange divisor)
    {
        if (divisor.Low <= -1) yield return new(divisor.Low, Int128.Min(divisor.High, -1));
        if (divisor.High >= 1) yield return new(Int128.Max(divisor.Low, 1), divisor.High);
    }
}
