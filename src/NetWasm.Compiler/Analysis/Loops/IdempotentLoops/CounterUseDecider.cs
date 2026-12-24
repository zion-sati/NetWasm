// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class CounterUseDecider : ICounterUseDecider
{
    public bool IsUsedOnlyToCount(ImmutableArray<CilInstruction> instructions, ConstantCountedLoop loop)
    {
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is
                {
                    Operation: CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal,
                    Operand: CilOperand.Index { Value: var local },
                } && local == loop.Counter &&
                index != loop.Jump - 1 && index != loop.Condition && index != loop.Increment && index != loop.Increment + 3)
            {
                return false;
            }
        }
        return true;
    }
}
