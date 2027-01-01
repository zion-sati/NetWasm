// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A value the walk holds: its source, and which value it is. Two slots with one identity hold one value of the running
// program, so a test of one narrows the other.
internal readonly record struct ValueSlot(ValueSource Source, int Identity)
{
    // The field an address on the stack points to.
    public ValueNodeKey? Address { get; init; }

    // The integer an instruction pushed as a constant.
    public int? Constant { get; init; }

    // The value a call or a type test that gave this one was asked about.
    public AnsweredSlot? Answered { get; init; }
}

// A slot passed to a call or a type test that gives the value whenever the slot's is null, or zero.
internal sealed record AnsweredSlot(ValueSlot Argument, int WhenNull)
{
    // What the argument's source may have given where one of the answers was given.
    public ValueSet Before(ValueSet answers) =>
        answers.Contains(WhenNull) ? ValueSet.All : Argument.Source.Transform.Before(ValueSet.NotZero);
}

// A slot a branch, or a comparison, tests, and what it says of its value.
internal readonly record struct ComparedValue(ValueSlot Slot, ValueTest Test);
