// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

/// <summary>
/// Finds the runtime features only finished code can tell a program uses. A module imports the runtime's functions before
/// its own are written, whether or not any calls them, and the runtime's link must export what a module imports. Where
/// nothing names any function of a feature, its imports name another runtime function instead, so the link can leave the
/// feature out. No import is removed: that would renumber every function of the module, and the link of the module with
/// the runtime drops an import nothing calls.
/// </summary>
internal sealed class UnusedRuntimeImportReplacer(IWasmIndexOperandScanner scanner) : IUnusedRuntimeImportReplacer
{
    // The runtime pack exports each feature's functions only for a module that lists the feature.
    private static readonly ImmutableDictionary<string, string> FeatureOfImport = ImmutableDictionary.CreateRange(
        StringComparer.Ordinal,
        [
            KeyValuePair.Create(RuntimeAbi.RuntimeHandleGet, NetWasmRuntimeFeatureIds.StrongHandles),
            KeyValuePair.Create(RuntimeAbi.RuntimeHandleNew, NetWasmRuntimeFeatureIds.StrongHandles),
            KeyValuePair.Create(RuntimeAbi.RuntimeFramesUnwind, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameEnter, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameEnterMapped, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameLeave, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameLeaveMapped, NetWasmRuntimeFeatureIds.ValueFrames),
        ]);

    private readonly IWasmIndexOperandScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));

    public UsedRuntimeImports Replace(
        ImmutableArray<WasmFunctionImport> imports,
        IReadOnlyList<WasmFunctionDefinition> functions,
        IReadOnlyCollection<WasmExport> exports)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(exports);
        var features = imports.Select(FeatureOf).ToArray();
        if (features.All(static feature => feature is null)) return new(imports, []);

        // A call and a function taken as a value (ref.func) both need the import.
        var used = OrderedParallel.Map(functions.Count, function => FeaturesNamed(functions[function].Body, features))
            .SelectMany(static named => named)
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

    private static string? FeatureOf(WasmFunctionImport import) =>
        import.Module == RuntimeAbi.RuntimeModule ? FeatureOfImport.GetValueOrDefault(import.Name) : null;

    private ImmutableArray<string> FeaturesNamed(byte[] body, string?[] features) =>
        [.. _scanner.Scan(body)
            .Where(operand => operand.Space == WasmIndexSpace.Function && operand.Index < (uint)features.Length)
            .Select(operand => features[operand.Index])
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
}
