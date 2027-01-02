// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

// The last store in the one block that enters the loop decides, when an ldc.i4 just before it gives its value.
internal sealed class LoopEntryConstantReader(ISlotAccessReader slots) : ILoopEntryConstantReader
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public int? Read(LoopMethod method, NaturalLoop loop, Slot slot)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(loop);
        var entries = method.Graph.Predecessors[loop.Header].Where(block => !loop.Blocks.Contains(block)).Take(2).ToList();
        if (entries is not [var entry]) return null;
        var instructions = method.Body.Instructions;
        var stored = new SlotAccess(slot, SlotAccessKind.Store);
        foreach (var index in method.Indices(entry).Reverse())
        {
            if (_slots.Read(instructions[index]) != stored) continue;
            return index > method.BlockStarts[entry] && instructions[index - 1].Operand is CilOperand.ConstantI4 { Value: var value }
                ? value
                : null;
        }
        return null;
    }
}
