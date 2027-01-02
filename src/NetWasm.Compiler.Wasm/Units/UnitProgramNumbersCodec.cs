// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Wasm.Units;

// The numbers of a hot-reload build's program, for a later compile to keep; a flag alone in another build's plans.
internal static class UnitProgramNumbersCodec
{
    public static void Write(UnitModelWriter writer, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(numbers);
        writer.Bool(numbers != ProgramNumbers.None);
        if (numbers == ProgramNumbers.None) return;
        writer.Int(numbers.Types.Count);
        foreach (var (name, type) in numbers.Types.OrderBy(static type => type.Value.TypeId))
        {
            writer.String(name);
            writer.Int(type.TypeId);
            writer.Int(type.LastSubtypeId);
        }
        writer.Int(numbers.StaticData.Count);
        foreach (var (key, placement) in numbers.StaticData.OrderBy(static data => data.Value.Address)
            .ThenBy(static data => data.Key.Kind).ThenBy(static data => data.Key.Name, StringComparer.Ordinal))
        {
            writer.Int((int)key.Kind);
            writer.String(key.Name);
            Placement(writer, placement);
        }
        Optional(writer, numbers.NextAddress);
        writer.Bool(numbers.StringLiterals is not null);
        if (numbers.StringLiterals is { } literals) Placement(writer, literals);
        Optional(writer, numbers.EndAddress);
        Named(writer, numbers.Functions);
        writer.Int(numbers.NextFunction);
        Optional(writer, numbers.EndFunction);
        Optional(writer, numbers.TypeCapacity);
        writer.Int(numbers.SpareTypeIds);
        Optional(writer, numbers.StaticRootCapacity);
        writer.Int(numbers.SpareStaticRoots);
        Ids(writer, numbers.StaticRoots);
        Named(writer, numbers.Filters);
        writer.Int(numbers.Assemblies.Length);
        foreach (var assembly in numbers.Assemblies) writer.String(assembly.Name);
        writer.Bool(numbers.StackTraces is not null);
        if (numbers.StackTraces is { } symbols) StackTraces(writer, symbols);
        writer.Int(numbers.Rooms.Count);
        foreach (var (kind, room) in numbers.Rooms.OrderBy(static room => room.Key))
        {
            writer.Int((int)kind);
            writer.Int(room);
        }
    }

    public static ProgramNumbers Read(UnitModelReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (!reader.Bool()) return ProgramNumbers.None;
        var types = ImmutableDictionary.CreateBuilder<string, TypeNumber>(StringComparer.Ordinal);
        for (var count = reader.Int(); count > 0; count--) types.Add(reader.String()!, new(reader.Int(), reader.Int()));
        var data = ImmutableDictionary.CreateBuilder<StaticDataKey, StaticDataPlacement>();
        for (var count = reader.Int(); count > 0; count--) data.Add(new((StaticDataKind)reader.Int(), reader.String()!), Placement(reader));
        var nextAddress = Optional(reader);
        StaticDataPlacement? literals = reader.Bool() ? Placement(reader) : null;
        var endAddress = Optional(reader);
        var functions = Named(reader);
        var nextFunction = reader.Int();
        var endFunction = Optional(reader);
        var typeCapacity = Optional(reader);
        var spareTypeIds = reader.Int();
        var staticRootCapacity = Optional(reader);
        var spareStaticRoots = reader.Int();
        var roots = Ids(reader);
        var filters = Named(reader);
        var assemblies = ImmutableArray.CreateBuilder<AssemblyIdentity>();
        for (var count = reader.Int(); count > 0; count--) assemblies.Add(new(reader.String()!));
        var symbols = reader.Bool() ? StackTraces(reader) : null;
        var rooms = ImmutableDictionary.CreateBuilder<StaticDataKind, int>();
        for (var count = reader.Int(); count > 0; count--) rooms.Add((StaticDataKind)reader.Int(), reader.Int());
        return new()
        {
            Types = types.ToImmutable(),
            StaticData = data.ToImmutable(),
            NextAddress = nextAddress,
            StringLiterals = literals,
            EndAddress = endAddress,
            Functions = functions,
            NextFunction = nextFunction,
            EndFunction = endFunction,
            TypeCapacity = typeCapacity,
            SpareTypeIds = spareTypeIds,
            StaticRootCapacity = staticRootCapacity,
            SpareStaticRoots = spareStaticRoots,
            StaticRoots = roots,
            Filters = filters,
            Assemblies = assemblies.ToImmutable(),
            StackTraces = symbols,
            Rooms = rooms.ToImmutable(),
        };
    }

    private static void StackTraces(UnitModelWriter writer, StackTraceNumbers symbols)
    {
        writer.Int(symbols.Names.Count);
        foreach (var (id, name) in symbols.Names.OrderBy(static symbol => symbol.Key))
        {
            writer.Int(id);
            writer.String(name);
        }
        writer.Int(symbols.Methods.Count);
        foreach (var (method, id) in symbols.Methods.OrderBy(static method => method.Value))
        {
            writer.Entity(method);
            writer.Int(id);
        }
        Named(writer, symbols.Instances);
        writer.Int(symbols.Lines.Count);
        foreach (var lines in symbols.Lines.Values.OrderBy(static lines => lines.Method))
        {
            writer.Int(lines.Method);
            writer.Int(lines.Locations.Length);
            foreach (var (offset, symbol) in lines.Locations)
            {
                writer.Int(offset);
                writer.Int(symbol);
            }
            Ids(writer, lines.Retired);
            Ids(writer, lines.Free);
        }
    }

    private static StackTraceNumbers StackTraces(UnitModelReader reader)
    {
        var names = ImmutableDictionary.CreateBuilder<int, string>();
        for (var count = reader.Int(); count > 0; count--) names.Add(reader.Int(), reader.String()!);
        var methods = ImmutableDictionary.CreateBuilder<EntityKey, int>();
        for (var count = reader.Int(); count > 0; count--) methods.Add(reader.Entity(), reader.Int());
        var instances = Named(reader);
        var lines = ImmutableDictionary.CreateBuilder<int, EditedMethodSymbols>();
        for (var count = reader.Int(); count > 0; count--)
        {
            var method = reader.Int();
            var locations = ImmutableArray.CreateBuilder<StackTraceLocationSymbol>();
            for (var left = reader.Int(); left > 0; left--) locations.Add(new(reader.Int(), reader.Int()));
            lines.Add(method, new(method, locations.ToImmutable(), Ids(reader), Ids(reader)));
        }
        return new(names.ToImmutable(), methods.ToImmutable(), instances, lines.ToImmutable());
    }

    private static void Named(UnitModelWriter writer, ImmutableDictionary<string, int> numbers)
    {
        writer.Int(numbers.Count);
        foreach (var (name, number) in numbers.OrderBy(static entry => entry.Value))
        {
            writer.String(name);
            writer.Int(number);
        }
    }

    private static ImmutableDictionary<string, int> Named(UnitModelReader reader)
    {
        var numbers = ImmutableDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        for (var count = reader.Int(); count > 0; count--) numbers.Add(reader.String()!, reader.Int());
        return numbers.ToImmutable();
    }

    private static void Ids(UnitModelWriter writer, ImmutableArray<int> ids)
    {
        writer.Int(ids.Length);
        foreach (var id in ids) writer.Int(id);
    }

    private static ImmutableArray<int> Ids(UnitModelReader reader)
    {
        var ids = ImmutableArray.CreateBuilder<int>();
        for (var count = reader.Int(); count > 0; count--) ids.Add(reader.Int());
        return ids.ToImmutable();
    }

    private static void Optional(UnitModelWriter writer, int? value)
    {
        writer.Bool(value is not null);
        if (value is { } present) writer.Int(present);
    }

    private static int? Optional(UnitModelReader reader) => reader.Bool() ? reader.Int() : null;

    private static void Placement(UnitModelWriter writer, StaticDataPlacement placement)
    {
        writer.Int(placement.Address);
        writer.Int(placement.Size);
    }

    private static StaticDataPlacement Placement(UnitModelReader reader) => new(reader.Int(), reader.Int());
}
