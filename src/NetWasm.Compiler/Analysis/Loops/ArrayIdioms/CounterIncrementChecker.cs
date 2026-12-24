// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class CounterIncrementChecker : ICounterIncrementChecker
{
    public bool Check(ImmutableArray<CilInstruction> instructions, int jump, int condition, int counter)
    {
        var increment = condition - 4;
        return increment > jump &&
            instructions[increment] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } &&
            read == counter &&
            instructions[increment + 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 1 } } &&
            instructions[increment + 2].Operation == CilOperation.Add &&
            instructions[increment + 3] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var written } } &&
            written == counter;
    }
}
