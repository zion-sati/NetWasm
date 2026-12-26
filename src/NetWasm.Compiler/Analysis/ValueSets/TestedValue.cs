// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets;

// 1 for a value the condition may pass, 0 for one it may fail.
internal sealed record TestedValue(ValueTest Condition) : ValueTransform
{
    public override ValueSet Apply(ValueSet values) =>
        (values.Meets(Condition.Passes) ? ValueSet.Of(1) : ValueSet.Empty)
            .Union(values.Meets(Condition.Fails) ? ValueSet.Zero : ValueSet.Empty);

    public override ValueSet Before(ValueSet wanted) =>
        (wanted.Contains(1) ? Condition.Passes : ValueSet.Empty)
            .Union(wanted.Contains(0) ? Condition.Fails : ValueSet.Empty);

    protected override ValueTransform? After(ValueTransform before) =>
        Test(new(before.Before(Condition.Passes), before.Before(Condition.Fails)));

    // It gives 0 or 1, which fewer bits keep.
    protected internal override ValueTransform? ThenNarrow() => this;

    protected internal override ValueTransform? ThenSubtract(int amount) => null;
}
