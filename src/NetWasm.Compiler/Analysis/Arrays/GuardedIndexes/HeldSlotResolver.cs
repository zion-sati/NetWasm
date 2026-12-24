// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// A slot still holds what was loaded from it when both ends are in one block, with no store to it between them, and the
// method never takes its address.
internal sealed class HeldSlotResolver : IHeldSlotResolver
{
    public Slot? Resolve(HeldSlots slots, int? producer, int consumer)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (producer is not { } load || Loaded(slots.Instructions[load]) is not { } slot || slots.Exposed.Contains(slot) ||
            slots.Blocks[load] != slots.Blocks[consumer])
        {
            return null;
        }
        if (!slots.Stores.TryGetValue(slot, out var stores)) return slot;
        // The first store after the load.
        var next = ~stores.BinarySearch(load);
        return next == stores.Length || stores[next] >= consumer ? slot : null;
    }

    private static Slot? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };
}
