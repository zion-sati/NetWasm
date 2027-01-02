// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RangeTests;

// A comparison of a local or argument with a constant, as the values it is true for: they reach from the constant to one end
// of Domain, which holds the values of Kind as the comparison reads them, with a sign or without. Its instructions begin at
// First, and Load is the one that reads the slot.
internal sealed record SlotRange(CilInstruction Load, CliValueKind Kind, IntegerRange Domain, IntegerRange Values, int First)
{
    // The values it is false for, which reach to the other end.
    public IntegerRange Others => Values.Low == Domain.Low ? new(Values.High + 1, Domain.High) : new(Domain.Low, Values.Low - 1);
}
