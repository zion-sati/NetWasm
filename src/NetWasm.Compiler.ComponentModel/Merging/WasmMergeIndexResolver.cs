// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>
/// Where each input's entities land: its definitions behind the merged imports and the earlier
/// inputs' definitions, and its imports where the input that provides them put them.
/// </summary>
internal sealed class WasmMergeIndexResolver
{
    private const int Kinds = 5;
    private readonly WasmMergeModule[] _modules;
    private readonly Dictionary<string, int> _names;
    private readonly int[][] _typeMaps;
    private readonly int[][] _mergedImports;
    private readonly int[][] _bases;
    private readonly int[][] _functionSlots;

    public WasmMergeIndexResolver(WasmMergeModule[] modules, Dictionary<string, int> names, int[][] typeMaps,
        WasmMergeImports imports, int[][] functionSlots)
    {
        _modules = modules;
        _names = names;
        _typeMaps = typeMaps;
        _mergedImports = imports.Merged;
        _functionSlots = functionSlots;
        _bases = new int[modules.Length][];
        var next = imports.OfKind.Select(ofKind => ofKind.Count).ToArray();
        for (var module = 0; module < modules.Length; module++)
        {
            _bases[module] = new int[Kinds];
            for (byte kind = 0; kind < Kinds; kind++)
            {
                _bases[module][kind] = next[kind];
                next[kind] += modules[module].Defined(kind);
            }
        }
        FunctionCount = next[WasmMergeModule.FunctionKind];
    }

    // The merged module's functions, imports included.
    public int FunctionCount { get; }

    // Where each of an input's entities of a kind lands: its imports where they resolve, then
    // its definitions.
    public int[] Map(int module, byte kind)
    {
        var input = _modules[module];
        var imports = input.ImportsOfKind[kind];
        var map = new int[imports.Count + input.Defined(kind)];
        for (var index = 0; index < imports.Count; index++)
            map[index] = Resolve(module, imports[index], 0);
        for (var index = imports.Count; index < map.Length; index++)
            map[index] = Definition(module, kind, index - imports.Count);
        return map;
    }

    private int Definition(int module, byte kind, int defined) => kind == WasmMergeModule.FunctionKind
        ? _functionSlots[module][defined]
        : _bases[module][kind] + defined;

    private int Resolve(int module, int import, int depth)
    {
        var merged = _mergedImports[module][import];
        if (merged >= 0) return merged;
        var entry = _modules[module].Imports[import];
        var target = _names[entry.Module];
        var provider = _modules[target];
        var kind = WasmMergeModule.KindName(entry.Kind);
        var export = provider.Exports.FirstOrDefault(candidate => candidate.Name == entry.Name && candidate.Kind == entry.Kind)
            ?? throw WasmMergeRead.Invalid(
                $"'{_modules[module].Name}' imports {kind} '{entry.Name}' from '{entry.Module}', which does not export it");
        var imports = provider.ImportsOfKind[entry.Kind];
        if (export.Index >= imports.Count + provider.Defined(entry.Kind))
            throw WasmMergeRead.Invalid($"'{entry.Module}' exports {kind} '{entry.Name}' as an index it does not define");
        if (entry.Kind is WasmMergeModule.FunctionKind or WasmMergeModule.TagKind &&
            WasmExpressionRemapper.Mapped(_typeMaps[module], entry.Type) != ProvidedType(target, entry.Kind, export.Index))
        {
            throw WasmMergeRead.Invalid(
                $"'{_modules[module].Name}' imports {kind} '{entry.Name}' from '{entry.Module}' with another signature");
        }
        if (export.Index >= imports.Count)
            return Definition(target, entry.Kind, (int)export.Index - imports.Count);
        if (depth == _modules.Length)
            throw WasmMergeRead.Invalid($"'{entry.Module}' re-exports {kind} '{entry.Name}' in a cycle of imports");
        return Resolve(target, imports[(int)export.Index], depth + 1);
    }

    private int ProvidedType(int module, byte kind, uint index)
    {
        var provider = _modules[module];
        var imports = provider.ImportsOfKind[kind];
        var type = index < imports.Count
            ? provider.Imports[imports[(int)index]].Type
            : kind == WasmMergeModule.FunctionKind
                ? provider.Functions[(int)index - imports.Count]
                : provider.Tags[(int)index - imports.Count];
        return WasmExpressionRemapper.Mapped(_typeMaps[module], type);
    }
}
