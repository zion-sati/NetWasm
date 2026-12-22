// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class CounterInitialValueReader : ICounterInitialValueReader
{
    public int? Read(ImmutableArray<CilInstruction> instructions, int jump, int counter, HashSet<int> targets)
    {
        for (var index = jump - 1; index > 0; index--)
        {
            var instruction = instructions[index];
            if (targets.Contains(instructions[index + 1].Offset) || instruction.Operand is CilOperand.BranchTarget ||
                instruction.Operation is CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow)
            {
                return null;
            }
            if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } && local == counter)
            {
                // A store a branch reaches stores what that branch's path pushed, as `i = flag ? 0 : 2` joins there.
                return !targets.Contains(instruction.Offset) &&
                    instructions[index - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 and var value } }
                        ? value
                        : null;
            }
        }
        return null;
    }
}
