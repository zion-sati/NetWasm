// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The values an integer can hold, low to high, with 128-bit bounds so that
// adding or multiplying 64-bit bounds is exact.
internal readonly record struct IntegerRange(Int128 Low, Int128 High)
{
    public static readonly IntegerRange Int32 = new(int.MinValue, int.MaxValue);
    public static readonly IntegerRange Int64 = new(long.MinValue, long.MaxValue);

    public static IntegerRange? Of(CliValueKind kind) => kind switch
    {
        CliValueKind.I4 => Int32,
        CliValueKind.I8 => Int64,
        _ => null,
    };

    public bool Contains(Int128 value) => Low <= value && value <= High;

    public bool Within(IntegerRange other) => other.Low <= Low && High <= other.High;

    public IntegerRange Union(IntegerRange other) => new(Int128.Min(Low, other.Low), Int128.Max(High, other.High));

    public IntegerRange? Intersect(IntegerRange other)
    {
        var (low, high) = (Int128.Max(Low, other.Low), Int128.Min(High, other.High));
        return low <= high ? new(low, high) : null;
    }
}
