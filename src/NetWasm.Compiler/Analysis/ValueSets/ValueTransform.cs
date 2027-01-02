// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets;

// What a body does to a followed value on its way: nothing, a conversion to a narrower integer, the subtraction in front of
// a lowered switch, or a test that gives 0 or 1. Each distributes over unions, so a value that newly arrives crosses on its own.
internal abstract record ValueTransform
{
    public static ValueTransform Identity { get; } = new UnchangedValue();

    // Fewer bits of the value: 0 to 127 stay, and another may become any.
    public static ValueTransform Narrow { get; } = new NarrowedValue();

    // The value less the amount.
    public static ValueTransform Subtract(int amount) => new ShiftedValue(amount);

    // 1 for a value the test may pass, 0 for one it may fail.
    public static ValueTransform Test(ValueTest test) => new TestedValue(test);

    public abstract ValueSet Apply(ValueSet values);

    // The values that may give one of the wanted ones.
    public abstract ValueSet Before(ValueSet wanted);

    // This transform and then the next, or null where that is none of them.
    public ValueTransform? Then(ValueTransform next) => next.After(this);

    // The one before and then this.
    protected abstract ValueTransform? After(ValueTransform before);

    // This and then a conversion to fewer bits, or a subtraction.
    protected internal abstract ValueTransform? ThenNarrow();

    protected internal abstract ValueTransform? ThenSubtract(int amount);
}

// The values a test may pass and those it may fail. A value the set does not tell apart from others may do both.
internal readonly record struct ValueTest(ValueSet Passes, ValueSet Fails)
{
    public ValueTest Negated => new(Fails, Passes);
}
