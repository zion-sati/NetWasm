// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets;

internal sealed record UnchangedValue : ValueTransform
{
    public override ValueSet Apply(ValueSet values) => values;

    public override ValueSet Before(ValueSet wanted) => wanted;

    protected override ValueTransform? After(ValueTransform before) => before;

    protected internal override ValueTransform? ThenNarrow() => Narrow;

    protected internal override ValueTransform? ThenSubtract(int amount) => Subtract(amount);
}
