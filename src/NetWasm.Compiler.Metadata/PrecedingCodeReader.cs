// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class PrecedingCodeReader : IPrecedingCodeReader
{
    // A call and what it takes last, which tell apart the awaited calls and yielded values of a method.
    private const int Length = 3;

    public string Read(CilMethodBody body, int index)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var code = new Stack<string>();
        for (var before = Math.Min(index, body.Instructions.Length) - 1; before >= 0 && code.Count < Length; before--)
        {
            var instruction = body.Instructions[before];
            // A plain branch only lays the code out: an await added later puts one more before the first.
            if (instruction.Operation is not (CilOperation.Nop or CilOperation.Branch)) code.Push($"{instruction.Operation} {Text(instruction.Operand)}");
        }
        return string.Join("; ", code);
    }

    // A branch's target is an offset, which any edit moves.
    private static string Text(CilOperand operand) => operand switch
    {
        CilOperand.MethodInstance method => method.Value.CanonicalName,
        CilOperand.FieldInstance field => field.Value.CanonicalName,
        CilOperand.TypeIdentity type => type.Value.CanonicalName,
        CilOperand.BranchTarget => "",
        _ => operand.ToString(),
    };
}
