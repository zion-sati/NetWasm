// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class BranchLandingCounter : IBranchLandingCounter
{
    public int[] Count(ImmutableArray<CilInstruction> instructions)
    {
        var targets = instructions
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset)
            .ToHashSet();
        var landed = new int[instructions.Length + 1];
        for (var index = 0; index < instructions.Length; index++)
        {
            landed[index + 1] = landed[index] + (targets.Contains(instructions[index].Offset) ? 1 : 0);
        }
        return landed;
    }
}
