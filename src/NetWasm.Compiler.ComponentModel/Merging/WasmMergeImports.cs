// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>The imports no input resolves, each merged once, and where each input's import went.</summary>
internal sealed class WasmMergeImports
{
    private readonly WasmMergeModule[] _modules;
    private readonly Dictionary<string, int> _names;
    private readonly int[][] _typeMaps;
    private readonly List<(int Module, int Import)>[] _imports = [[], [], [], [], []];
    private readonly Dictionary<(byte Kind, string Module, string Name, string Descriptor), int> _importIndices = [];

    public WasmMergeImports(WasmMergeModule[] modules, Dictionary<string, int> names, int[][] typeMaps)
    {
        _modules = modules;
        _names = names;
        _typeMaps = typeMaps;
        Merged = [.. modules.Select((module, index) => module.Imports
            .Select((_, import) => Unresolved(index, import)).ToArray())];
    }

    // The merged imports of each kind, as (input, import).
    public IReadOnlyList<(int Module, int Import)>[] OfKind => _imports;

    // Each input's imports among the merged ones of their kind; -1 for one another input provides.
    public int[][] Merged { get; }

    // An import no input resolves: one merged import for each module, name and signature. -1
    // when another input provides it.
    private int Unresolved(int module, int import)
    {
        var entry = _modules[module].Imports[import];
        if (_names.ContainsKey(entry.Module)) return -1;
        var descriptor = entry.Kind is WasmMergeModule.FunctionKind or WasmMergeModule.TagKind
            ? WasmExpressionRemapper.Mapped(_typeMaps[module], entry.Type).ToString(CultureInfo.InvariantCulture)
            : Convert.ToBase64String(_modules[module].Bytes.AsSpan(entry.Descriptor.Start, entry.Descriptor.Length));
        var key = (entry.Kind, entry.Module, entry.Name, descriptor);
        if (!_importIndices.TryGetValue(key, out var index))
        {
            index = _imports[entry.Kind].Count;
            _imports[entry.Kind].Add((module, import));
            _importIndices.Add(key, index);
        }
        return index;
    }
}
