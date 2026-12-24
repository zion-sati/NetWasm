// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class SlotStoreFinder : ISlotStoreFinder
{
    public IReadOnlyDictionary<Slot, List<int>> Find(ImmutableArray<CilInstruction> instructions)
    {
        var stores = new Dictionary<Slot, List<int>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Stored(instructions[index]) is not { } slot) continue;
            if (!stores.TryGetValue(slot, out var at)) stores[slot] = at = [];
            at.Add(index);
        }
        return stores;
    }

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };
}
