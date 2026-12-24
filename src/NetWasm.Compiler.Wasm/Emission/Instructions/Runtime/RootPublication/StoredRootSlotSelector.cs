// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class StoredRootSlotSelector(IDeferredRootSelector deferredRoots) : IStoredRootSlotSelector
{
    private readonly IDeferredRootSelector _deferredRoots = deferredRoots ?? throw new ArgumentNullException(nameof(deferredRoots));

    public StoredRootSlots Select(RootPublicationSite site)
    {
        var context = site.Context;
        var bySlot = site.BySlot;
        context.RootClearElisions.TryGetValue((site.Offset, site.ConstructorCall), out var knownZero);
        context.RootValueElisions.TryGetValue(site.Offset, out var unchanged);
        // A deferrable root whose slot holds null stays unpublished, like a dead slot that holds null.
        var deferred = site.ConstructorCall ? [] : _deferredRoots.Select(context.RootMap, site.Safepoint, knownZero);
        bool Stored(int slot) =>
            !(!site.ConstructorCall && bySlot[slot] is not null && unchanged?.Contains(slot) == true) &&
            !((bySlot[slot] is null || deferred.Contains(bySlot[slot]!.Value)) && knownZero?.Contains(slot) == true) &&
            !(bySlot[slot] is { } authoritative && context.AuthoritativeRootSlots.ContainsKey(authoritative));
        // A live root needs the frame even where its slot is not written here (an authoritative slot, a value the slot
        // still holds), so a safepoint with one enters it.
        return new(
            Enumerable.Range(0, bySlot.Length).Where(Stored).ToHashSet(),
            site.Roots.Any(source => !deferred.Contains(source)));
    }
}
