// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>The merged module's function types, each kept once.</summary>
internal sealed class WasmMergeTypes
{
    private readonly List<byte[]> _types = [];
    private readonly Dictionary<string, int> _typeIndices = new(StringComparer.Ordinal);

    public IReadOnlyList<byte[]> All => _types;

    public int Add(ReadOnlySpan<byte> type)
    {
        var key = Convert.ToBase64String(type);
        if (!_typeIndices.TryGetValue(key, out var index))
        {
            index = _types.Count;
            _types.Add(type.ToArray());
            _typeIndices.Add(key, index);
        }
        return index;
    }
}
