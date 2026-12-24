// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class UnreachableInstructionEraser : IUnreachableInstructionEraser
{
    public CilMethodBody Erase(CilMethodBody body, ControlFlowGraph graph)
    {
        var dead = graph.Blocks
            .Where(block => !graph.ReachableBlocks.Contains(block.Index))
            .SelectMany(block => block.Instructions)
            .Where(instruction => instruction.Operation is not
                (CilOperation.Nop or CilOperation.Return or CilOperation.Throw or
                 CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter) &&
                instruction.Operand is not CilOperand.BranchTarget)
            .Select(instruction => instruction.Offset)
            .ToHashSet();
        return dead.Count == 0 ? body : body with
        {
            Instructions = [.. body.Instructions.Select(instruction => dead.Contains(instruction.Offset)
                ? instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
                : instruction)],
        };
    }
}
