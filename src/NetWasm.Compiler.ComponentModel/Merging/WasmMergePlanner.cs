// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>Plans where every input's entities land in the merged module.</summary>
internal static class WasmMergePlanner
{
    // The names give each input's index by the name others import its exports under.
    public static WasmMergeLayout Plan(WasmMergeModule[] modules, Dictionary<string, int> names)
    {
        var types = new WasmMergeTypes();
        int[][] typeMaps = [.. modules.Select(module => module.Types
            .Select(type => types.Add(module.Bytes.AsSpan(type.Start, type.Length))).ToArray())];
        var imports = new WasmMergeImports(modules, names, typeMaps);
        var (slots, order) = WasmMergeFunctionOrder.Place(modules, imports.OfKind[WasmMergeModule.FunctionKind].Count);
        var resolver = new WasmMergeIndexResolver(modules, names, typeMaps, imports, slots);
        var data = 0;
        var elements = 0;
        var starts = new List<int>();
        var indices = new WasmMergeIndices[modules.Length];
        for (var module = 0; module < modules.Length; module++)
        {
            var input = modules[module];
            indices[module] = new(typeMaps[module], resolver.Map(module, 0), resolver.Map(module, 1),
                resolver.Map(module, 2), resolver.Map(module, 3), resolver.Map(module, 4),
                [.. Enumerable.Range(data, input.Data.Count)], [.. Enumerable.Range(elements, input.Elements.Count)]);
            data += input.Data.Count;
            elements += input.Elements.Count;
            if (input.Start is { } start) starts.Add(WasmExpressionRemapper.Mapped(indices[module].Functions!, start));
        }
        // More than one start function: one more function calls each, in input order.
        var startType = starts.Count > 1 ? types.Add([0x60, 0x00, 0x00]) : -1;
        return new(modules, types.All, typeMaps, imports.OfKind, order, resolver.FunctionCount, indices, starts, startType);
    }
}
