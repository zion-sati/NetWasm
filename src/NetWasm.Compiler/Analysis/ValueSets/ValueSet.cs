// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.ValueSets;

// A set of 32-bit integers a followed value may be: each of 0 to 127 on its own, and every other integer as one member
// (VALUE_SET_REACHABILITY_DESIGN.md, 4.1). ExpressionType, the largest enum a program switches on here, has 85 members.
internal readonly record struct ValueSet(UInt128 Values, bool Other)
{
    // The integers a set tells apart.
    internal const int Count = 128;

    public static ValueSet Empty => default;

    public static ValueSet All { get; } = new(UInt128.MaxValue, true);

    public static ValueSet Zero { get; } = Of(0);

    public static ValueSet NotZero { get; } = Zero.Complement;

    // Of a reference: a box of a struct that may change (IChangeableStructClassifier), told from null, which is 0, and from
    // every other object the analysis saw made, which is 1.
    public static ValueSet StructBox { get; } = Of(2);

    // What a comparison gives.
    public static ValueSet Booleans { get; } = new(3, false);

    public static ValueSet Of(int value) =>
        (uint)value < Count ? new(UInt128.One << value, false) : new(UInt128.Zero, true);

    // 0 up to and without the limit.
    public static ValueSet Below(int limit) =>
        new(limit >= Count ? UInt128.MaxValue : limit <= 0 ? UInt128.Zero : (UInt128.One << limit) - 1, false);

    public bool IsEmpty => Values == UInt128.Zero && !Other;

    public bool IsAll => Values == UInt128.MaxValue && Other;

    public ValueSet Complement => new(~Values, !Other);

    public bool Contains(int value) => (uint)value < Count ? (Values >> value & 1) != 0 : Other;

    public ValueSet Union(ValueSet other) => new(Values | other.Values, Other || other.Other);

    public ValueSet Intersect(ValueSet other) => new(Values & other.Values, Other && other.Other);

    public ValueSet Except(ValueSet other) => Intersect(other.Complement);

    public bool Meets(ValueSet other) => !Intersect(other).IsEmpty;

    // The values in order, a run of them by its ends.
    public override string ToString()
    {
        if (IsAll) return "any";
        var parts = new List<string>();
        for (var value = 0; value < Count; value++)
        {
            if (!Contains(value)) continue;
            var first = value;
            while (value + 1 < Count && Contains(value + 1)) value++;
            parts.Add(first == value ? $"{first}" : $"{first}-{value}");
        }
        if (Other) parts.Add("others");
        return $"{{{string.Join(", ", parts)}}}";
    }
}
