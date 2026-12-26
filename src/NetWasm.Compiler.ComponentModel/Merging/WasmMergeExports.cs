// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>The merged module's exports.</summary>
internal static class WasmMergeExports
{
    // The exports the selection keeps, in input order, with the input each comes from.
    public static List<(WasmMergeExport Export, int Module)> Select(WasmMergeModule[] modules, WasmExportFilter? filter)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<(WasmMergeExport, int)>();
        for (var index = 0; index < modules.Length; index++)
        {
            if (modules[index].HasInternalExports) continue;
            foreach (var export in modules[index].Exports)
            {
                if (!names.Add(export.Name))
                    throw WasmMergeRead.Invalid($"two modules to merge both export '{export.Name}'");
                if (filter?.Keeps(export.Name, export.Kind) ?? true) kept.Add((export, index));
            }
        }
        filter?.Complete();
        return kept;
    }
}
