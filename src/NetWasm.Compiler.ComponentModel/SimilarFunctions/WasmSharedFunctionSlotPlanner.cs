// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// A copy's callees stand side by side, so it hands over one slot however many they are. Copies that name the same callees
// in the same order share their slots.
public sealed class WasmSharedFunctionSlotPlanner : IWasmSharedFunctionSlotPlanner
{
    public WasmSharedFunctionSlots Plan(IReadOnlyList<WasmSharedFunction> functions, uint firstSlot)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var table = new List<uint>();
        var runs = new Dictionary<string, uint>(StringComparer.Ordinal);
        var slots = new List<IReadOnlyList<uint>>();
        foreach (var function in functions)
        {
            if (function.Callees.Count == 0)
            {
                slots.Add([]);
                continue;
            }
            slots.Add([.. function.Copied.Copies.Select(copy => firstSlot + Slot(function, copy, table, runs))]);
        }
        return new(table, slots);
    }

    private static uint Slot(WasmSharedFunction function, WasmFunctionCopy copy, List<uint> table, Dictionary<string, uint> runs)
    {
        uint[] callees = [.. function.Callees.Select(place => (uint)copy.Places[place].Value)];
        var key = string.Join(',', callees);
        if (!runs.TryGetValue(key, out var slot))
        {
            slot = (uint)table.Count;
            runs.Add(key, slot);
            table.AddRange(callees);
        }
        return slot;
    }
}
