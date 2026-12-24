// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class InvariantSlotDescriber(ISlotDeclaredTypeReader types) : IInvariantSlotDescriber
{
    private readonly ISlotDeclaredTypeReader _slots = types ?? throw new ArgumentNullException(nameof(types));

    public InvariantSlot? Describe(CilMethodBody body, Slot slot, bool address, IReadOnlyDictionary<Slot, List<int>> stores,
        Func<StoreBlockIndex> storeBlocks, int conditionBlock)
    {
        if (address)
        {
            return Addressed(body, slot) is { } element ? new InvariantSlot(slot.IsArgument, slot.Index, element, false) : null;
        }
        var storedPast = false;
        if (stores.ContainsKey(slot))
        {
            var index = storeBlocks();
            // The condition is reachable: the loop's instructions are entered only through it, and one of them
            // made an access.
            storedPast = index.Walk.StrictlyDominatesAny(conditionBlock, index.Blocks[slot]);
        }
        return new InvariantSlot(slot.IsArgument, slot.Index, null, storedPast);
    }

    // The type a managed address slot points at, when its declared type says, it is closed and it is no pointer: a
    // struct method's this points at the struct.
    private CliTypeIdentity? Addressed(CilMethodBody body, Slot slot)
    {
        var type = _slots.Read(body, slot);
        while (type is { Shape: CliTypeShape.Modified, ElementType: { } unmodified }) type = unmodified;
        // A pointer is no type argument the mark can take.
        return type is
        {
            Shape: CliTypeShape.ManagedByReference,
            ElementType:
            {
                ContainsGenericParameters: false,
                Shape: not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer),
            } element,
        }
            ? element
            : null;
    }
}
