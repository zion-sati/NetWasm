// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// `var entries = _entries;` and then `entries[i]` or `entries.Length`: every way on from the store passes the access before
// anything else reads the slot's array, so the access, which has the array checked for null, can read its length and data
// address for all that follow.
internal sealed class ArrayFirstAccessFinder : IArrayFirstAccessFinder
{
    public ArrayFirstAccesses Find(
        StructuredMethod method, ImmutableHashSet<ArrayReferenceSlot> slots, ImmutableDictionary<int, ArrayReferenceSlot> accesses)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(accesses);
        var stores = ImmutableHashSet.CreateBuilder<int>();
        var firsts = ImmutableHashSet.CreateBuilder<int>();
        foreach (var block in method.Blocks.Values)
        {
            var stored = new Dictionary<ArrayReferenceSlot, int>();
            foreach (var instruction in block.Instructions)
            {
                if (instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
                {
                    var slot = new ArrayReferenceSlot(instruction.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(instruction));
                    if (slots.Contains(slot)) stored[slot] = instruction.Offset;
                }
                else if (accesses.TryGetValue(instruction.Offset, out var accessed) && stored.Remove(accessed, out var store))
                {
                    stores.Add(store);
                    firsts.Add(instruction.Offset);
                }
            }
        }
        return new(stores.ToImmutable(), firsts.ToImmutable());
    }
}
