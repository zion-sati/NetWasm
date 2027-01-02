// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what <see cref="KeptProgramWriter"/> wrote.</summary>
internal sealed class KeptProgramReader(UnitModelReader models)
{
    private readonly UnitModelReader _models = models ?? throw new ArgumentNullException(nameof(models));
    private readonly List<MethodInstanceModel> _methods = [];
    private readonly List<FieldInstanceModel> _fields = [];
    private readonly List<ImmutableArray<DispatchTargetModel>> _targets = [];

    internal bool Bool() => _models.Bool();

    internal int Int() => _models.Int();

    internal long Long() => _models.Long();

    internal string? OptionalString() => _models.String();

    internal string String() => _models.String() ?? throw new InvalidDataException("A kept program lacks a name.");

    internal EntityKey Entity() => _models.Entity();

    internal CliTypeIdentity? OptionalType() => _models.Type();

    internal CliTypeIdentity Type() => _models.Type() ?? throw new InvalidDataException("A kept program lacks a type.");

    internal MethodInstanceModel Method() => Known(_methods, _models.Method);

    internal FieldInstanceModel Field() => Known(_fields, _models.Field);

    internal EntityKey? OptionalEntity() => Bool() ? Entity() : null;

    internal int? OptionalInt() => Bool() ? Int() : null;

    internal MethodSignatureModel Signature() => _models.Signature();

    internal ImmutableArray<DispatchTargetModel> Targets() =>
        Known(_targets, () => Many(() => new DispatchTargetModel(Type(), Method())));

    internal T? Optional<T>(Func<T> read) where T : class => Bool() ? read() : null;

    internal ImmutableArray<T> Many<T>(Func<T> read)
    {
        var count = Count();
        var items = ImmutableArray.CreateBuilder<T>(count);
        for (var index = 0; index < count; index++) items.Add(read());
        return items.MoveToImmutable();
    }

    internal ImmutableDictionary<TKey, T> Values<TKey, T>(Func<T> read, Func<T, TKey> key) where TKey : notnull
    {
        var items = ImmutableDictionary.CreateBuilder<TKey, T>();
        for (var count = Count(); count > 0; count--)
        {
            var item = read();
            items.Add(key(item), item);
        }
        return items.ToImmutable();
    }

    // A dictionary that enumerates its entries as they were written.
    internal ProgramDictionary<string, T> Entries<T>(Func<T> read, Func<T, string> key)
    {
        var count = Count();
        var items = new Dictionary<string, T>(count, StringComparer.Ordinal);
        for (; count > 0; count--)
        {
            var item = read();
            items.Add(key(item), item);
        }
        return ProgramCollections.Adopt(items);
    }

    internal ImmutableDictionary<TKey, T> Pairs<TKey, T>(Func<TKey> readKey, Func<T> read) where TKey : notnull
    {
        var items = ImmutableDictionary.CreateBuilder<TKey, T>();
        for (var count = Count(); count > 0; count--) items.Add(readKey(), read());
        return items.ToImmutable();
    }

    private int Count() => Int() is >= 0 and var count ? count : throw new InvalidDataException("A kept program counts fewer than no items.");

    private T Known<T>(List<T> read, Func<T> next)
    {
        var index = Int();
        if (index >= 0) return index < read.Count ? read[index] : throw new InvalidDataException("A kept program refers to an unknown member.");
        var item = next();
        read.Add(item);
        return item;
    }
}
