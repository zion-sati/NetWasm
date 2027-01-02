// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// x = checked(x + value), x = checked(x + value * factor), x = x + (long)value and x = checked(x + (long)value) all become
// x = x + value. A loop's body parser takes one fold of a local, so each local has at most one addition.
internal sealed class AdditionMarker : IAdditionMarker
{
    public MarkedStatements Mark(ReadOnlySpan<CilInstruction> statements)
    {
        var body = new List<CilInstruction>();
        var additions = new Dictionary<int, MarkedAddition>();
        for (var index = 0; index < statements.Length; index++)
        {
            // In x = checked(value + x * factor) the factor is not the value's, nor is the sign extension in x = value + (long)x. The
            // parser takes neither left in.
            if (ReadAddition(statements[index..]) is { } addition && !((addition.Factor != 1 || addition.Widens) && EndsLoading(body, addition.Local)))
            {
                additions[addition.Local] = addition;
                body.Add(Instruction(CilOperation.Add, new CilOperand.None()));
                index += addition.Length - 1;
                continue;
            }
            body.Add(statements[index]);
        }
        return new(body, additions);
    }

    private static bool EndsLoading(List<CilInstruction> body, int local) =>
        body.FindLast(static instruction => instruction.Operation != CilOperation.Nop) is
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } && loaded == local;

    // The addition the statements start with, just before the store of its local.
    private static MarkedAddition? ReadAddition(ReadOnlySpan<CilInstruction> statements) => statements switch
    {
        [{ Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: not 0 and var factor } },
        { Operation: CilOperation.MultiplyChecked },
        { Operation: CilOperation.AddChecked },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new MarkedAddition(local, 3, Checked: true, Widens: false, factor),
        [{ Operation: CilOperation.AddChecked },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new MarkedAddition(local, 1, Checked: true, Widens: false, Factor: 1),
        [{ Operation: CilOperation.ConvertInt64 },
        { Operation: CilOperation.Add },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new MarkedAddition(local, 2, Checked: false, Widens: true, Factor: 1),
        [{ Operation: CilOperation.ConvertInt64 },
        { Operation: CilOperation.AddChecked },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new MarkedAddition(local, 2, Checked: true, Widens: true, Factor: 1),
        _ => null,
    };
}
