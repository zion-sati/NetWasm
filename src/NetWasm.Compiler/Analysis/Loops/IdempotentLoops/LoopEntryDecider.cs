// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class LoopEntryDecider : ILoopEntryDecider
{
    public bool IsEnteredOnlyFromAbove(ImmutableArray<CilInstruction> instructions, ConstantCountedLoop loop)
    {
        var back = loop.Condition + 2;
        var first = instructions[loop.Jump - 1].Offset;
        var last = instructions[back].Offset;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (index != loop.Jump && index != back &&
                instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } && target >= first && target <= last)
            {
                return false;
            }
        }
        return true;
    }
}
