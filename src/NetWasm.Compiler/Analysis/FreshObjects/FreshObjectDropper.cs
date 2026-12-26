// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal sealed class FreshObjectDropper : IFreshObjectDropper
{
    public FreshObjectState Drop(FreshObjectState state, FreshValue? value)
    {
        ArgumentNullException.ThrowIfNull(state);
        var pending = new Stack<FreshValue?>([value]);
        while (pending.TryPop(out var next))
        {
            if (next is not FreshValue.Object dropped || !state.Objects.TryGetValue(dropped.Site, out var fields)) continue;
            foreach (var held in fields.Values) pending.Push(held);
            state = Forget(state, dropped);
        }
        return state;
    }

    private static FreshObjectState Forget(FreshObjectState state, FreshValue.Object dropped)
    {
        var objects = state.Objects.Remove(dropped.Site);
        foreach (var (site, fields) in objects)
        {
            foreach (var (field, _) in fields.Where(field => dropped.Equals(field.Value)))
            {
                objects = objects.SetItem(site, objects[site].SetItem(field, null));
            }
        }
        return new(
            state.Stack.Top(state.Stack.Depth, (_, value) => dropped.Equals(value) ? null : value),
            state.Slots.RemoveRange(state.Slots.Where(slot => slot.Value == dropped.Site).Select(static slot => slot.Key)),
            objects)
        {
            PossibleSlots = state.PossibleSlots.Except(state.PossibleSlots.Where(slot => slot.Site == dropped.Site)),
        };
    }
}
