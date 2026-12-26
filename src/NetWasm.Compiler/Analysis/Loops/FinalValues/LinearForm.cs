// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

/// <summary>A 32-bit sum of locals and arguments, each times a constant, plus a constant, wrapping as IL's add and mul do.</summary>
/// <remarks>No coefficient is zero, so the slots it names are the ones its value depends on.</remarks>
internal sealed record LinearForm(ImmutableDictionary<Slot, int> Coefficients, int Constant)
{
    public static LinearForm Of(int constant) => new(ImmutableDictionary<Slot, int>.Empty, constant);

    public static LinearForm Of(Slot slot) => new(ImmutableDictionary<Slot, int>.Empty.Add(slot, 1), 0);

    public int CoefficientOf(Slot slot) => Coefficients.GetValueOrDefault(slot);

    public LinearForm Plus(LinearForm other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var sum = Coefficients;
        foreach (var (slot, coefficient) in other.Coefficients)
        {
            var added = unchecked(CoefficientOf(slot) + coefficient);
            sum = added == 0 ? sum.Remove(slot) : sum.SetItem(slot, added);
        }
        return new(sum, unchecked(Constant + other.Constant));
    }

    public LinearForm Times(int factor)
    {
        var product = ImmutableDictionary<Slot, int>.Empty;
        foreach (var (slot, coefficient) in Coefficients)
        {
            var scaled = unchecked(coefficient * factor);
            if (scaled != 0) product = product.Add(slot, scaled);
        }
        return new(product, unchecked(Constant * factor));
    }
}
