// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class FunctionSlotPlanner : IFunctionSlotPlanner
{
    private const byte FunctionKind = 0, TableKind = 1;

    public FunctionSlotPlan Plan(WasmMergeModule module, ImmutableArray<int> slotted, int reservedSlots)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (module.UsesTypedReferences) throw WasmMergeRead.TypedReferences();
        _ = SingleMemory.Of(module);
        if (module.Elements.Count != 0)
            throw WasmMergeRead.Invalid("a hot-reload build needs a module that fills no table of its own");
        var imported = module.ImportsOfKind[FunctionKind].Count;
        var functions = imported + module.Functions.Count;
        var types = new Dictionary<uint, uint>(slotted.Length);
        foreach (var function in slotted)
        {
            if (function < imported || function >= functions)
                throw WasmMergeRead.Invalid($"function {function} is not defined by the module, so a patch cannot replace it");
            types[(uint)function] = module.Functions[function - imported];
        }
        var entered = module.Exports.Where(static export => export.Kind == FunctionKind).Select(static export => export.Index)
            .Concat(module.Start is { } start ? [start] : [])
            .Where(types.ContainsKey).Distinct().Order();
        var forwarders = new SortedDictionary<uint, uint>();
        foreach (var function in entered) forwarders.Add(function, (uint)(functions + forwarders.Count));
        return new(new(types, (uint)(module.ImportsOfKind[TableKind].Count + module.Tables.Count)), forwarders, (uint)functions, (uint)(functions + reservedSlots));
    }
}
