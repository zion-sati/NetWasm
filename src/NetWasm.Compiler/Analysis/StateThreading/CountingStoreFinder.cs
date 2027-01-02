// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class CountingStoreFinder : ICountingStoreFinder
{
    public ImmutableHashSet<int> Find(ImmutableArray<CilInstruction> instructions)
    {
        var found = ImmutableHashSet.CreateBuilder<int>();
        // A rewrite before may have left nops between the instructions.
        var code = instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        for (var index = 3; index < code.Length; index++)
        {
            if (code[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } &&
                code[index - 1].Operation is CilOperation.Add or CilOperation.Subtract &&
                code[index - 2].Operation == CilOperation.LoadInt32 &&
                code[index - 3] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } && loaded == stored)
            {
                found.Add(code[index].Offset);
            }
        }
        return found.ToImmutable();
    }
}
