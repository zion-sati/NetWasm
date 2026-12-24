// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations;

// A push that is popped disappears, and so does an allocation whose constructor only initializes the new object, when nothing
// can enter between the push and the pop.
internal sealed class UnusedPushRewriter(IDroppedValueClassifier dropped) : IUnusedPushRewriter
{
    private readonly IDroppedValueClassifier _dropped = dropped ?? throw new ArgumentNullException(nameof(dropped));

    public bool Rewrite(CilInstruction[] instructions, IReadOnlySet<int> entries)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(entries);
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation == CilOperation.Nop ||
                Next(instructions, entries, index) is not { } next ||
                instructions[next].Operation != CilOperation.Pop ||
                _dropped.Classify(instructions[index]) is not { } pops)
            {
                continue;
            }
            // The pushed value is dropped; keep popping what it consumed.
            instructions[index] = pops > 0 ? Pop(instructions[index]) : Nop(instructions[index]);
            instructions[next] = pops > 1 ? instructions[next] : Nop(instructions[next]);
            changed = true;
        }
        return changed;
    }

    private static int? Next(CilInstruction[] instructions, IReadOnlySet<int> entries, int index)
    {
        for (var next = index + 1; next < instructions.Length; next++)
        {
            if (entries.Contains(instructions[next].Offset))
            {
                return null;
            }
            if (instructions[next].Operation != CilOperation.Nop)
            {
                return next;
            }
        }
        return null;
    }

    private static CilInstruction Pop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
