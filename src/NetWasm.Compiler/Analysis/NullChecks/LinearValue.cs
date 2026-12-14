// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

// The slots a linear value sums, each with its coefficient: none, one (First), or two in slot order. Two values with the
// same terms differ by their constants alone, in the target's native-width arithmetic.
internal readonly record struct LinearTerms(Slot? First, Int128 FirstCoefficient, Slot? Second, Int128 SecondCoefficient)
{
    public bool Mentions(Slot slot) => Is(First, slot) || Is(Second, slot);

    // The coefficient of the slot, 0 when the terms do not mention it.
    public Int128 Coefficient(Slot slot) => Is(First, slot) ? FirstCoefficient : Is(Second, slot) ? SecondCoefficient : 0;

    private static bool Is(Slot? term, Slot slot) => term is { } held && held == slot;
}

// A value as its terms plus a constant, computed in the target's native-width arithmetic, which wraps as its addresses
// do: what a native int's adds, subtractions and multiplications by a constant, and Unsafe's offsetting of an address
// compute. Every coefficient and constant is the exact integer the instructions compute modulo 2^N, so two values with
// the same terms differ by exactly the difference of their constants, modulo 2^N. A value more than two slots make up,
// or whose numbers grow past 2^62, is not followed.
internal readonly record struct LinearValue(LinearTerms Terms, Int128 Constant)
{
    private static readonly Int128 Limit = Int128.One << 62;

    public static LinearValue Of(Slot slot) => new(new(slot, 1, null, 0), 0);

    public static LinearValue Of(Int128 constant) => new(default, constant);

    public bool IsConstant => Terms.First is null;

    // Whether a number stays within the bound every coefficient and constant is kept under.
    public static bool Fits(Int128 number) => Int128.Abs(number) < Limit;

    public bool Mentions(Slot slot) => Terms.Mentions(slot);

    public LinearValue? Plus(LinearValue other)
    {
        var sum = this;
        foreach (var (slot, coefficient) in other.Pairs())
        {
            if (sum.With(slot, coefficient) is not { } added) return null;
            sum = added;
        }
        return Bounded(sum with { Constant = sum.Constant + other.Constant });
    }

    // Within the bound, as the bound is symmetric.
    public LinearValue Negated() =>
        new(Terms with { FirstCoefficient = -Terms.FirstCoefficient, SecondCoefficient = -Terms.SecondCoefficient }, -Constant);

    public LinearValue? Times(Int128 factor) => !Fits(factor) ? null : Bounded(Normalized(new(
        Terms with { FirstCoefficient = Terms.FirstCoefficient * factor, SecondCoefficient = Terms.SecondCoefficient * factor },
        Constant * factor)));

    // The same value after a store set the slot to its old value plus `shift`: each old value is the new one less the
    // shift, so the constant takes the slot's coefficient times the shift away.
    public LinearValue? Shifted(Slot slot, Int128 shift) =>
        Fits(shift) ? Bounded(this with { Constant = Constant - Terms.Coefficient(slot) * shift }) : null;

    private (Slot Slot, Int128 Coefficient)[] Pairs() => Terms switch
    {
        { First: null } => [],
        { First: { } first, Second: null } => [(first, Terms.FirstCoefficient)],
        { First: { } first, Second: { } second } => [(first, Terms.FirstCoefficient), (second, Terms.SecondCoefficient)],
    };

    // The value with `coefficient` times the slot added, its terms kept in slot order and a term whose coefficient
    // cancels to 0 dropped; null when that needs a third slot.
    private LinearValue? With(Slot slot, Int128 coefficient)
    {
        var pairs = Pairs();
        var index = Array.FindIndex(pairs, pair => pair.Slot == slot);
        if (index >= 0)
        {
            pairs[index].Coefficient += coefficient;
        }
        else
        {
            if (pairs.Length == 2) return null;
            pairs = [.. pairs, (slot, coefficient)];
        }
        return Normalized(new(Build(pairs), Constant));
    }

    private static LinearTerms Build((Slot Slot, Int128 Coefficient)[] pairs)
    {
        // At most two: With adds a third to none.
        Array.Sort(pairs, static (left, right) => left.Slot.CompareTo(right.Slot));
        return pairs.Length switch
        {
            0 => default,
            1 => new(pairs[0].Slot, pairs[0].Coefficient, null, 0),
            _ => new(pairs[0].Slot, pairs[0].Coefficient, pairs[1].Slot, pairs[1].Coefficient),
        };
    }

    // Terms whose coefficient is 0 contribute nothing, so they are dropped and the value compares equal to one
    // without them.
    private static LinearValue Normalized(LinearValue value) =>
        new(Build(Array.FindAll(value.Pairs(), static pair => pair.Coefficient != 0)), value.Constant);

    private static LinearValue? Bounded(LinearValue value) =>
        Fits(value.Constant) && Fits(value.Terms.FirstCoefficient) && Fits(value.Terms.SecondCoefficient) ? value : null;
}
