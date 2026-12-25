// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class MovedLineNamer : IMovedLineNamer
{
    public bool TryName(EditedMethodSymbols symbols, ImmutableArray<WasmSourceLocation> now, List<string?> names)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(names);
        // Code that asked for no symbols reports none, and a method the sources no longer have keeps its names.
        if (symbols.Locations.IsEmpty || now.IsEmpty) return true;
        if (symbols.Locations.Length != now.Length) return false;
        var moved = new List<(int Symbol, string Name)>(now.Length);
        for (var index = 0; index < now.Length; index++)
        {
            var (offset, id) = symbols.Locations[index];
            var name = StackTraceSymbolTable.LocationName(names[symbols.Method]!, now[index]);
            if (offset != now[index].Offset || name is null != (id == symbols.Method)) return false;
            if (name is not null) moved.Add((id, name));
        }
        foreach (var (id, name) in moved) names[id] = name;
        return true;
    }
}
