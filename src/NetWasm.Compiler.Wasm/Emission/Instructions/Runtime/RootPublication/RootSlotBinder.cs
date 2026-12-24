// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class RootSlotBinder : IRootSlotBinder
{
    public ImmutableArray<RootSource?> Bind(MethodRootMap map, ImmutableArray<RootSource> roots)
    {
        var bySlot = new RootSource?[map.SlotCount];
        foreach (var source in roots)
        {
            if (!map.Slots.TryGetValue(source, out var slot) ||
                slot < 0 || slot >= bySlot.Length)
            {
                throw new InvalidOperationException(
                    $"Root source {source} has no valid physical slot.");
            }
            if (bySlot[slot] is not null)
            {
                throw new InvalidOperationException(
                    $"Multiple live root sources use physical slot {slot}.");
            }
            bySlot[slot] = source;
        }
        return [.. bySlot];
    }
}
