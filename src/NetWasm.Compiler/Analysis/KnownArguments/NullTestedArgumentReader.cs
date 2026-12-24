// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal sealed class NullTestedArgumentReader : INullTestedArgumentReader
{
    public int? Read(
        ValidatedControlFlowGraph validated, StackSlotOrigins origins, int block, IReadOnlySet<int> addressedLocals)
    {
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(origins);
        ArgumentNullException.ThrowIfNull(addressedLocals);
        var tested = validated.Graph.GetBlock(block);
        var branch = tested.Instructions[^1];
        if (branch.Operation is not (CilOperation.BranchIfTrue or CilOperation.BranchIfFalse))
        {
            return null;
        }
        var consumer = branch.Offset;
        var throughLocal = false;
        while (origins.Producer(consumer, validated.InstructionEntryStacks[consumer].Length - 1) is { } producer)
        {
            var value = validated.Graph.MethodBody.Instructions[producer];
            switch (value)
            {
                case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }:
                    return argument;
                case { Operation: CilOperation.Duplicate }:
                    consumer = value.Offset;
                    break;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } when
                    !throughLocal && !addressedLocals.Contains(local):
                    if (StoreBefore(tested, value.Offset, local) is not { } store) return null;
                    throughLocal = true;
                    consumer = store;
                    break;
                default:
                    return null;
            }
        }
        return null;
    }

    // The offset of the block's last store of the local before the instruction at the offset.
    private static int? StoreBefore(BasicBlock block, int offset, int local)
    {
        int? store = null;
        foreach (var instruction in block.Instructions)
        {
            if (instruction.Offset == offset) return store;
            if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } && stored == local)
            {
                store = instruction.Offset;
            }
        }
        return null;
    }
}
