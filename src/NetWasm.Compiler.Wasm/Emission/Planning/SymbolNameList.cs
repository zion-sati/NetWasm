// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class SymbolNameList(List<string?> names) : ISymbolNames
{
    private readonly List<string?> _names = names ?? throw new ArgumentNullException(nameof(names));

    public int NextId => _names.Count;

    [DisallowNull]
    public string? this[int id] { get => _names[id]; set => _names[id] = value; }

    public int Add(string name)
    {
        _names.Add(name);
        return _names.Count - 1;
    }
}
