// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Allocations;

// A store to a local that is never read leaves its value to be dropped: it becomes a pop.
internal sealed class UnreadStoreRewriter : IUnreadStoreRewriter
{
    public bool Rewrite(CilInstruction[] instructions)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        var read = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadLocalAddress)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToHashSet();
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored } &&
                !read.Contains(stored.Value))
            {
                instructions[index] = instructions[index] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                changed = true;
            }
        }
        return changed;
    }
}
