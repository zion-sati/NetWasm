// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal sealed class InvariantExpressionMover : IInvariantExpressionMover
{
    public void Move(
        List<CilInstruction> prefix,
        List<CilInstruction>[] replacements,
        ImmutableArray<CilInstruction> instructions,
        int[] targets,
        int first,
        int last,
        int local)
    {
        // The copy's branches land on its own instructions, and a branch
        // past its end on the store that keeps the value.
        var copyStart = prefix.Count;
        for (var index = first; index < last; index++)
        {
            var instruction = instructions[index];
            var operand = instruction.Operand is CilOperand.BranchTarget
                ? RenumberedInstructions.Local(copyStart + targets[index] - first)
                : instruction.Operand;
            prefix.Add(new CilInstruction(0, 1, instruction.Operation, operand) { CallSite = instruction.CallSite, InlinedFrom = instruction.InlinedFrom });
            replacements[index] = [];
        }
        prefix.Add(new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)));
        // The first instruction keeps its offset, so a jump to it still lands.
        replacements[first] = [new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local))];
    }
}
