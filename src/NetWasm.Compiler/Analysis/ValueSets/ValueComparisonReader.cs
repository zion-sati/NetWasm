// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets;

// An integer outside 0 to 127 is not the constant where the constant is inside, and as an unsigned one it is above it.
// Any other comparison of it may go both ways.
internal sealed class ValueComparisonReader : IValueComparisonReader
{
    public ValueTest? Read(CilOperation operation, int constant, bool constantIsFirst = false) => operation switch
    {
        CilOperation.CompareEqual or CilOperation.BranchIfEqual => Equal(constant),
        CilOperation.BranchIfNotEqual or CilOperation.BranchIfTrue => Equal(constant).Negated,
        CilOperation.BranchIfFalse => Equal(constant),
        CilOperation.CompareLessThanSigned or CilOperation.BranchIfLessThanSigned =>
            constantIsFirst ? Below(constant, inclusive: true).Negated : Below(constant, inclusive: false),
        CilOperation.CompareGreaterThanSigned or CilOperation.BranchIfGreaterThanSigned =>
            constantIsFirst ? Below(constant, inclusive: false) : Below(constant, inclusive: true).Negated,
        CilOperation.BranchIfLessThanOrEqualSigned =>
            constantIsFirst ? Below(constant, inclusive: false).Negated : Below(constant, inclusive: true),
        CilOperation.BranchIfGreaterThanOrEqualSigned =>
            constantIsFirst ? Below(constant, inclusive: true) : Below(constant, inclusive: false).Negated,
        CilOperation.CompareLessThanUnsigned or CilOperation.BranchIfLessThanUnsigned =>
            constantIsFirst ? BelowUnsigned(constant, inclusive: true).Negated : BelowUnsigned(constant, inclusive: false),
        CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned =>
            constantIsFirst ? BelowUnsigned(constant, inclusive: false) : BelowUnsigned(constant, inclusive: true).Negated,
        CilOperation.BranchIfLessThanOrEqualUnsigned =>
            constantIsFirst ? BelowUnsigned(constant, inclusive: false).Negated : BelowUnsigned(constant, inclusive: true),
        CilOperation.BranchIfGreaterThanOrEqualUnsigned =>
            constantIsFirst ? BelowUnsigned(constant, inclusive: true) : BelowUnsigned(constant, inclusive: false).Negated,
        _ => null,
    };

    private static ValueTest Equal(int constant)
    {
        var equal = ValueSet.Of(constant);
        // Another integer outside the set equals an outside constant or not.
        return new(equal, equal.Other ? ValueSet.All : equal.Complement);
    }

    private static ValueTest Below(int constant, bool inclusive)
    {
        var below = ValueSet.Below(inclusive && constant < ValueSet.Count ? constant + 1 : constant);
        return new(below with { Other = true }, below.Complement);
    }

    private static ValueTest BelowUnsigned(int constant, bool inclusive)
    {
        if (constant is < 0 or >= ValueSet.Count) return new(ValueSet.All, new(0, true));
        var below = ValueSet.Below(inclusive ? constant + 1 : constant);
        return new(below, below.Complement);
    }
}
