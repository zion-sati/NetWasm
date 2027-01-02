// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

internal sealed class SidecarSymbolNames(SymbolSidecarView sidecar, int? nextId) : IChangedSymbolNames
{
    private readonly SymbolSidecarView _sidecar = sidecar;
    private readonly SortedDictionary<int, string> _given = [];

    public int NextId { get; private set; } = Math.Max(nextId ?? 1, sidecar.Count == 0 ? 1 : sidecar.Id(sidecar.Count - 1) + 1);

    [DisallowNull]
    public string? this[int id]
    {
        get => _given.TryGetValue(id, out var name) ? name : Kept(id);
        set
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(id, NextId);
            _given[id] = value;
        }
    }

    public ImmutableArray<WasmStackTraceSymbol> Changed
    {
        get
        {
            var changed = ImmutableArray.CreateBuilder<WasmStackTraceSymbol>();
            foreach (var (id, name) in _given)
                if (name != Kept(id)) changed.Add(new(id, name));
            return changed.ToImmutable();
        }
    }

    public int Add(string name)
    {
        var id = NextId++;
        _given[id] = name;
        return id;
    }

    private string? Kept(int id) => _sidecar.Find(id) is >= 0 and var entry ? _sidecar.Name(entry) : null;
}
