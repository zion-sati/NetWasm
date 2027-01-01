// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FallingIndexes;

// The store and the instructions after it up to the jump run in a row: nothing lands on any of them, or branches away.
internal sealed class FallingIndexStartReader : IFallingIndexStartReader
{
    public int? Read(MethodBranchLayout layout, int jump, int index)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var code = layout.Instructions;
        var sequence = new InstructionSequence(code);
        for (var at = jump; at > 0; at--)
        {
            if (at != jump && code[at].Operand is CilOperand.BranchTarget) return null;
            if (code[at] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored } || stored.Value != index) continue;
            var subtract = sequence.Previous(at, 0);
            var step = subtract < 0 ? -1 : sequence.Previous(subtract, 0);
            var length = step < 0 ? -1 : sequence.Previous(step, 0);
            return length >= 0 && code[subtract].Operation == CilOperation.Subtract &&
                code[step] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 1 } } &&
                code[length] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
                !StoredOrEntered(layout, length + 1, at, local) && !StoredOrEntered(layout, at + 1, jump, local)
                    ? local
                    : null;
        }
        return null;
    }

    private static bool StoredOrEntered(MethodBranchLayout layout, int from, int to, int local)
    {
        for (var at = from; at <= to; at++)
        {
            if (layout.Sources.ContainsKey(at) ||
                layout.Instructions[at] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored } && stored.Value == local)
            {
                return true;
            }
        }
        return false;
    }
}
