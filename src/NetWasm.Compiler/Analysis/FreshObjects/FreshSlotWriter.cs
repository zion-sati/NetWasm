// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// What was known to be the slot's value is not it any more. A slot whose address is taken may be read where the flow does
// not see it.
internal sealed class FreshSlotWriter(IFreshObjectDropper dropper) : IFreshSlotWriter
{
    // Inlining copies an object to a local for each call on it. The bound keeps a state's size from growing with the body.
    internal const int MaximumSlots = 256;

    private readonly IFreshObjectDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public FreshObjectState Write(FreshObjectMethod method, FreshObjectState state, Slot slot)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(state);
        state = Overwrite(state with { Stack = state.Stack.Pop(out var value) }, new(slot));
        if (value is not FreshValue.Object { Site: var site }) return state;
        if (method.Exposed.Contains(slot)) return _dropper.Drop(state, value);
        while (state.Slots.Count >= MaximumSlots) state = _dropper.Drop(state, new FreshValue.Object(state.Objects.Keys.Min()));
        return state.Objects.ContainsKey(site) ? state with { Slots = state.Slots.SetItem(slot, site) } : state;
    }

    private static FreshObjectState Overwrite(FreshObjectState state, FreshValue.Copy former)
    {
        var objects = state.Objects;
        foreach (var (site, fields) in state.Objects)
        {
            foreach (var (field, _) in fields.Where(field => former.Equals(field.Value)))
            {
                objects = objects.SetItem(site, objects[site].SetItem(field, null));
            }
        }
        return new(state.Stack.Top(state.Stack.Depth, (_, value) => former.Equals(value) ? null : value), state.Slots.Remove(former.Slot), objects)
        {
            PossibleSlots = state.PossibleSlots.Except(state.PossibleSlots.Where(slot => slot.Slot == former.Slot)),
        };
    }
}
