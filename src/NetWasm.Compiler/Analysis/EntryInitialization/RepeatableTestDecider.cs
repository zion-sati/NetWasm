// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// A header that loads only arguments, locals and constants and computes with them,
// so it writes nothing (where the loop runs, the header runs twice, and `while (i++ < n)` would count twice), cannot
// throw and reads no static field; and it works only on values it pushes itself, which its branch consumes.
internal sealed class RepeatableTestDecider : IRepeatableTestDecider
{
    public bool IsRepeatable(IReadOnlyList<CilInstruction> header)
    {
        ArgumentNullException.ThrowIfNull(header);
        var depth = 0;
        foreach (var instruction in header)
        {
            if (TestStackEffect(instruction) is not { } effect) return false;
            depth -= effect.Pops;
            if (depth < 0) return false;
            depth += effect.Pushes;
        }
        return depth == 0;
    }

    // What an instruction a pure test may use takes from the stack and puts on it (the shared tables' numbers,
    // CilStackEffects, its fixed control transfers for the two-operand branches); null for any other instruction.
    private static (int Pops, int Pushes)? TestStackEffect(CilInstruction instruction) =>
        IsPureTestOperation(instruction.Operation)
            ? CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction)
            : null;

    private static bool IsPureTestOperation(CilOperation operation) => operation is
        CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadLocal or CilOperation.LoadInt32 or
        CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or
        CilOperation.Duplicate or CilOperation.Pop or CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or
        CilOperation.Negate or CilOperation.OnesComplement or
        >= CilOperation.ConvertInt32 and <= CilOperation.ConvertFloatUnsigned or
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
        CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
        CilOperation.ShiftRightUnsigned or >= CilOperation.CompareEqual and <= CilOperation.CompareLessThanUnsigned or
        >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned;
}
