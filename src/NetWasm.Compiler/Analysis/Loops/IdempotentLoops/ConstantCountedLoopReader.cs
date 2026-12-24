// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class ConstantCountedLoopReader : IConstantCountedLoopReader
{
    public ConstantCountedLoop? Read(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int jump)
    {
        ArgumentNullException.ThrowIfNull(indices);
        if (jump < 2 ||
            instructions[jump] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var test } } ||
            !indices.TryGetValue(test, out var condition) || condition < jump + 6 || condition + 3 >= instructions.Length ||
            instructions[condition] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            instructions[condition + 1] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var limit } } ||
            instructions[condition + 2] is not
            {
                Operation: CilOperation.BranchIfLessThanSigned,
                Operand: CilOperand.BranchTarget { Offset: var start },
            } ||
            start != instructions[jump + 1].Offset ||
            instructions[jump - 2] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var initial } } ||
            instructions[jump - 1] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var initialized } } ||
            initialized != counter || initial >= limit)
        {
            return null;
        }
        var increment = condition - 4;
        return instructions[increment] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } && read == counter &&
            instructions[increment + 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var step } } &&
            instructions[increment + 2].Operation == CilOperation.Add &&
            instructions[increment + 3] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var written } } && written == counter &&
            (long)limit - 1 + step <= int.MaxValue
            ? new ConstantCountedLoop(jump, increment, condition, counter)
            : null;
    }
}
