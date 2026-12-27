// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class SymbolNamesFactory : ISymbolNamesFactory
{
    public ISymbolNames Create(IReadOnlyDictionary<int, string> running)
    {
        ArgumentNullException.ThrowIfNull(running);
        var names = new List<string?>(new string?[running.Keys.DefaultIfEmpty(0).Max() + 1]);
        foreach (var (id, name) in running) names[id] = name;
        return new SymbolNameList(names);
    }
}
