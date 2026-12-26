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
}

// A slot a branch, or a comparison, tests, and what it says of its value.
internal readonly record struct ComparedValue(ValueSlot Slot, ValueTest Test);
