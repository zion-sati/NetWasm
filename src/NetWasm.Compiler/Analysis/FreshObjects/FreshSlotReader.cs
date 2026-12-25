// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// What a slot that may hold an object gives could be used to write to it, so the object goes.
internal sealed class FreshSlotReader(IFreshObjectDropper dropper) : IFreshSlotReader
{
    private readonly IFreshObjectDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public FreshObjectState Read(FreshObjectMethod method, FreshObjectState state, Slot slot)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(state);
        state = state.PossibleSlots.Where(possible => possible.Slot == slot)
            .Aggregate(state, (known, possible) => _dropper.Drop(known, new FreshValue.Object(possible.Site)));
        FreshValue? value = state.Slots.TryGetValue(slot, out var site) ? new FreshValue.Object(site)
            : method.Exposed.Contains(slot) ? null
            : new FreshValue.Copy(slot);
        return state with { Stack = state.Stack.Push(value) };
    }
}
