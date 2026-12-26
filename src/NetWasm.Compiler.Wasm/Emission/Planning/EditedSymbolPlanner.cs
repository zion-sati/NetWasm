// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>
/// A symbol keeps its name while code of the version before may report it, so a location takes a symbol the method holds
/// under the name it needs, else one its version before last left, else a new one. Two locations of a line share a symbol.
/// </summary>
internal sealed class EditedSymbolPlanner : IEditedSymbolPlanner
{
    public EditedMethodSymbols Plan(EditedMethodSymbols held, ImmutableArray<WasmSourceLocation> locations, List<string?> names)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(names);
        var method = names[held.Method]!;
        var last = held.Locations.Select(static location => location.SymbolId).Where(id => id != held.Method).Distinct().ToArray();
        var byName = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in last) byName.TryAdd(names[id]!, id);
        var free = new Queue<int>(held.Free.Concat(held.Retired));
        var used = new HashSet<int>();
        var symbols = ImmutableArray.CreateBuilder<StackTraceLocationSymbol>(locations.Length);
        foreach (var location in locations.OrderBy(static location => location.Offset))
        {
            var id = held.Method;
            if (StackTraceSymbolTable.LocationName(method, location) is { } name)
            {
                if (!byName.TryGetValue(name, out id))
                {
                    if (!free.TryDequeue(out id))
                    {
                        id = names.Count;
                        names.Add(null);
                    }
                    names[id] = name;
                    byName.Add(name, id);
                }
                used.Add(id);
            }
            symbols.Add(new(location.Offset, id));
        }
        return new(held.Method, symbols.MoveToImmutable(), [.. last.Where(id => !used.Contains(id))], [.. free]);
    }
}
