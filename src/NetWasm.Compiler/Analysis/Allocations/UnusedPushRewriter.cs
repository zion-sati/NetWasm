// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations;

// A push that is popped disappears, and so does an allocation whose constructor only initializes the new object. The push and
// the pop have room for two pops of what the push took; one that took more needs more instructions (UnusedConstructionRewriter).
internal sealed class UnusedPushRewriter(IDroppedPushFinder dropped) : IUnusedPushRewriter
{
    private readonly IDroppedPushFinder _dropped = dropped ?? throw new ArgumentNullException(nameof(dropped));

    public bool Rewrite(CilInstruction[] instructions, IReadOnlySet<int> entries)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(entries);
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (_dropped.Find(instructions, entries, index) is not { Taken: <= 2 } push)
            {
                continue;
            }
            // The pushed value is dropped; keep popping what it consumed.
            instructions[index] = push.Taken > 0 ? Pop(instructions[index]) : Nop(instructions[index]);
            instructions[push.Pop] = push.Taken > 1 ? instructions[push.Pop] : Nop(instructions[push.Pop]);
            changed = true;
        }
        return changed;
    }

    private static CilInstruction Pop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
