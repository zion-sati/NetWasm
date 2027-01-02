// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The fields running code uses that are to get their first value from a store.
internal sealed class AwaitedFields
{
    private readonly List<ValueNodeKey> _fields = [];

    internal void Add(ValueNodeKey field) => _fields.Add(field);

    // Those added since the last call.
    internal IReadOnlyList<ValueNodeKey> Take()
    {
        ValueNodeKey[] taken = [.. _fields];
        _fields.Clear();
        return taken;
    }
}
