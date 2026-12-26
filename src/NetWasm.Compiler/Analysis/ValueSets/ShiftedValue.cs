// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets;

// The value less the amount.
internal sealed record ShiftedValue(int Amount) : ValueTransform
{
    public override ValueSet Apply(ValueSet values)
    {
        if (values.Other) return ValueSet.All;
        var moved = Shifted(values.Values, Amount);
        return new(moved, Shifted(moved, -(long)Amount) != values.Values);
    }

    public override ValueSet Before(ValueSet wanted)
    {
        if (wanted.IsEmpty) return wanted;
        var kept = Shifted(wanted.Values, -(long)Amount);
        var leaving = ~Shifted(UInt128.MaxValue, -(long)Amount);
        return new(wanted.Other ? kept | leaving : kept, true);
    }

    protected override ValueTransform? After(ValueTransform before) => before.ThenSubtract(Amount);

    // Fewer bits do not keep a difference: 9 - 200 in a byte is 65.
    protected internal override ValueTransform? ThenNarrow() => null;

    protected internal override ValueTransform? ThenSubtract(int amount) =>
        (long)Amount + amount is var sum and >= int.MinValue and <= int.MaxValue ? Subtract((int)sum) : null;

    private static UInt128 Shifted(UInt128 values, long amount) =>
        amount is <= -ValueSet.Count or >= ValueSet.Count ? UInt128.Zero
        : amount >= 0 ? values >> (int)amount : values << (int)-amount;
}
