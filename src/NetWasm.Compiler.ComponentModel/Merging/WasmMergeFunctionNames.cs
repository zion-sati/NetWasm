// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>The merged functions' names.</summary>
internal static class WasmMergeFunctionNames
{
    // The function names the inputs' name sections give, under their merged indices; an imported
    // function that another input defines takes the name its definition has there.
    public static SortedDictionary<int, string> Of(WasmMergeLayout layout)
    {
        var names = new SortedDictionary<int, string>();
        foreach (var definitions in new[] { true, false })
        {
            for (var index = 0; index < layout.Modules.Length; index++)
            {
                var module = layout.Modules[index];
                if (module.NameSection is not { } range) continue;
                var imported = module.ImportsOfKind[WasmMergeModule.FunctionKind].Count;
                foreach (var (function, name) in WasmFunctionNames.Read(module.Bytes, range))
                {
                    if (function < imported == definitions) continue;
                    names.TryAdd(WasmExpressionRemapper.Mapped(layout.Indices[index].Functions!, function), name);
                }
            }
        }
        return names;
    }
}
