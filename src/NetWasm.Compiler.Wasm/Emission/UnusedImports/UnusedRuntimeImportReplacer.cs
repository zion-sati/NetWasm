// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

/// <summary>
/// Finds the runtime features only finished code can tell a program uses. A module imports the runtime's functions before
/// its own are written, whether or not any calls them, and the runtime's link must export what a module imports. Where
/// nothing names any function of a feature, its imports name another runtime function instead, so the link can leave the
/// feature out. No import is removed: that would renumber every function of the module, and the link of the module with
/// the runtime drops an import nothing calls.
/// </summary>
internal sealed class UnusedRuntimeImportReplacer(IImportFeatureReader importFeatures, INamedFeatureReader named) : IUnusedRuntimeImportReplacer
{
    private readonly IImportFeatureReader _importFeatures = importFeatures ?? throw new ArgumentNullException(nameof(importFeatures));
    private readonly INamedFeatureReader _named = named ?? throw new ArgumentNullException(nameof(named));

    public UsedRuntimeImports Replace(
        ImmutableArray<WasmFunctionImport> imports,
        IReadOnlyList<WasmFunctionDefinition> functions,
        IReadOnlyCollection<WasmExport> exports)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(exports);
        var features = _importFeatures.Read(imports);
        if (features.All(static feature => feature is null)) return new(imports, []);

        var used = OrderedParallel.Map(functions.Count, function => _named.Read(functions[function].Body, features))
            .SelectMany(static found => found)
            .Concat(exports.Where(export => export.Kind == WasmExportKind.Function && export.Index < features.Length)
                .Select(export => features[export.Index]))
            .OfType<string>()
            .ToImmutableSortedSet(StringComparer.Ordinal);
        if (features.All(feature => feature is null || used.Contains(feature))) return new(imports, [.. used]);

        // Every module that imports the runtime imports what starts it.
        var replacement = imports.First(static import =>
            import.Module == RuntimeAbi.RuntimeModule && import.Name == RuntimeAbi.RuntimeInitialize);
        return new(
            [.. imports.Select((import, index) =>
                features[index] is { } feature && !used.Contains(feature) ? replacement : import)],
            [.. used]);
    }
}
