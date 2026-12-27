// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>
/// Numbers the symbols of a program that takes the place of a running one: a method that one shows keeps its own and, where
/// its lines only moved, those its code takes; what is new gets those after them. A method that is gone keeps its names,
/// which code that still runs may report.
/// </summary>
internal sealed class RunningStackTraceTableBuilder(StackTraceNumbers running, IEditedSymbolPlanner edited, IMovedLineNamer moved,
    ISymbolNamesFactory names) : IStackTraceTableBuilder
{
    private readonly StackTraceNumbers _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IEditedSymbolPlanner _edited = edited ?? throw new ArgumentNullException(nameof(edited));
    private readonly IMovedLineNamer _moved = moved ?? throw new ArgumentNullException(nameof(moved));
    private readonly ISymbolNamesFactory _names = names ?? throw new ArgumentNullException(nameof(names));

    public StackTraceSymbolTable Build(IReadOnlyList<(EntityKey Method, string Name)> directMethods,
        IReadOnlyList<NamedConstructedMethod> constructedMethods,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sourceLocations)
    {
        ArgumentNullException.ThrowIfNull(directMethods);
        ArgumentNullException.ThrowIfNull(constructedMethods);
        ArgumentNullException.ThrowIfNull(sourceLocations);
        var names = _names.Create(_running.Names);
        var direct = directMethods.ToImmutableDictionary(static method => method.Method,
            method => Own(_running.Methods.TryGetValue(method.Method, out var id) ? id : names.NextId, method.Name));
        var constructed = constructedMethods.ToImmutableDictionary(static method => method.Instance,
            method => Own(_running.Instances.TryGetValue(method.Instance, out var id) ? id : names.NextId, method.Name), StringComparer.Ordinal);
        var lines = _running.Lines.ToBuilder();
        var locations = ImmutableDictionary.CreateBuilder<int, ImmutableArray<StackTraceLocationSymbol>>();
        foreach (var (definition, id) in directMethods.Select(method => (method.Method, direct[method.Method]))
            .Concat(constructedMethods.Select(method => (method.DefinitionKey, constructed[method.Instance]))))
        {
            if (!sourceLocations.TryGetValue(definition, out var found) || found.IsEmpty) continue;
            var now = found.Sort(static (left, right) => left.Offset.CompareTo(right.Offset));
            var held = lines.GetValueOrDefault(id) ?? new(id, [], [], []);
            if (held.Locations.IsEmpty || !_moved.TryName(held, now, names)) lines[id] = held = _edited.Plan(held, now, names);
            locations.Add(id, held.Locations);
        }
        var symbols = Enumerable.Range(0, names.NextId).Select(id => (name: names[id], id)).Where(static symbol => symbol.name is not null)
            .Select(static symbol => new WasmStackTraceSymbol(symbol.id, symbol.name!)).ToImmutableArray();
        return new(direct, constructed, symbols, locations.ToImmutable())
        {
            Numbers = new(symbols.ToImmutableDictionary(static symbol => symbol.Id, static symbol => symbol.Name),
                _running.Methods.SetItems(direct), _running.Instances.SetItems(constructed), lines.ToImmutable()),
        };

        int Own(int id, string name)
        {
            if (id == names.NextId) return names.Add(name);
            names[id] = name;
            return id;
        }
    }
}
