// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal sealed class SlotElementAccessReader(IHeldSlotResolver held) : ISlotElementAccessReader
{
    private readonly IHeldSlotResolver _held = held ?? throw new ArgumentNullException(nameof(held));

    public SlotElementAccess? Read(HeldSlots slots, int place)
    {
        ArgumentNullException.ThrowIfNull(slots);
        var consumed = slots.Instructions[place].Operation is CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference ? 3 : 2;
        return _held.Resolve(slots, slots.Producer(place, consumed - 1), place) is { } array &&
            Index(slots, slots.Producer(place, consumed - 2), place) is var (index, added)
                ? new(array, index, added)
                : null;
    }

    // The slot and the constant of at least zero whose sum the producer pushed, through any constants added on the way.
    private (Slot Index, int Added)? Index(HeldSlots slots, int? producer, int access)
    {
        var added = 0L;
        while (producer is { } sum && slots.Instructions[sum].Operation == CilOperation.Add &&
            slots.Producer(sum, 0) is { } term &&
            slots.Instructions[term] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } })
        {
            added += constant;
            producer = slots.Producer(sum, 1);
        }
        return added is >= 0 and <= int.MaxValue && _held.Resolve(slots, producer, access) is { } index ? (index, (int)added) : null;
    }
}
