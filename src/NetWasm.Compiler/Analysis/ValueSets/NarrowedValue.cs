// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets;

internal sealed record NarrowedValue : ValueTransform
{
    public override ValueSet Apply(ValueSet values) => values.Other ? ValueSet.All : values;

    public override ValueSet Before(ValueSet wanted) => wanted.IsEmpty ? wanted : wanted with { Other = true };

    protected override ValueTransform? After(ValueTransform before) => before.ThenNarrow();

    protected internal override ValueTransform? ThenNarrow() => this;

    // What is not 0 to 127 is already any value after a subtraction.
    protected internal override ValueTransform? ThenSubtract(int amount) => Subtract(amount);
}
