// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes a program's models. A method or field that many places name is written once.</summary>
internal sealed class KeptProgramWriter(UnitModelWriter models, KeptModelComparers comparers)
{
    private readonly UnitModelWriter _models = models ?? throw new ArgumentNullException(nameof(models));
    private readonly Dictionary<MethodInstanceModel, int> _methods = new(comparers.Methods);
    private readonly Dictionary<FieldInstanceModel, int> _fields = new(comparers.Fields);
    private readonly Dictionary<DispatchTargetModel[], int> _targets = new(comparers.Targets);

    internal void Bool(bool value) => _models.Bool(value);

    internal void Int(int value) => _models.Int(value);

    internal void Long(long value) => _models.Long(value);

    internal void String(string? value) => _models.String(value);

    internal void Entity(EntityKey key) => _models.Entity(key);

    internal void Type(CliTypeIdentity? type) => _models.Type(type);

    internal void Method(MethodInstanceModel method)
    {
        if (Known(_methods, method)) return;
        _models.Method(method);
    }

    internal void Field(FieldInstanceModel field)
    {
        if (Known(_fields, field)) return;
        _models.Field(field);
    }

    internal void OptionalEntity(EntityKey? key)
    {
        Bool(key is not null);
        if (key is { } value) Entity(value);
    }

    internal void OptionalInt(int? value)
    {
        Bool(value is not null);
        if (value is { } number) Int(number);
    }

    internal void Signature(MethodSignatureModel signature) => _models.Signature(signature);

    // A call's targets, which the analysis shares among the calls it found the same ones for.
    internal void Targets(ImmutableArray<DispatchTargetModel> targets)
    {
        if (Known(_targets, ImmutableCollectionsMarshal.AsArray(targets)!)) return;
        Many(targets, target =>
        {
            Type(target.ReceiverType);
            Method(target.Method);
        });
    }

    internal void Optional<T>(T? value, Action<T> write) where T : class
    {
        Bool(value is not null);
        if (value is not null) write(value);
    }

    // A collection that keeps an order is written in it, for the program may depend on it. One that has none, whose items
    // come in another order in every process, is written sorted, so equal programs are written alike.
    internal void Many<T>(IReadOnlyCollection<T> items, Action<T> write)
    {
        Int(items.Count);
        foreach (var item in items) write(item);
    }

    internal void Many<T>(ImmutableArray<T> items, Action<T> write)
    {
        Int(items.Length);
        foreach (var item in items) write(item);
    }

    internal void Many<T>(ImmutableHashSet<T> items, Action<T> write)
    {
        Int(items.Count);
        foreach (var item in items.OrderBy(Name, StringComparer.Ordinal)) write(item);
    }

    internal void Pairs<TKey, T>(IReadOnlyDictionary<TKey, T> items, Action<TKey> writeKey, Action<T> write)
    {
        Int(items.Count);
        foreach (var (key, item) in items.OrderBy(static pair => Name(pair.Key), StringComparer.Ordinal))
        {
            writeKey(key);
            write(item);
        }
    }

    // Dictionaries whose keys their values give.
    internal void Values<T>(ProgramDictionary<string, T> items, Action<T> write)
    {
        Int(items.Count);
        foreach (var (_, item) in items) write(item);
    }

    internal void Values<TKey, T>(ImmutableDictionary<TKey, T> items, Action<T> write) where TKey : notnull
    {
        Int(items.Count);
        foreach (var (_, item) in items.OrderBy(static pair => Name(pair.Key), StringComparer.Ordinal)) write(item);
    }

    private static string Name<T>(T item) => item switch
    {
        string text => text,
        CliTypeIdentity type => type.CanonicalName,
        _ => string.Create(CultureInfo.InvariantCulture, $"{item}"),
    };

    private bool Known<T>(Dictionary<T, int> written, T item) where T : class
    {
        if (written.TryGetValue(item, out var index))
        {
            Int(index);
            return true;
        }
        Int(-1);
        written.Add(item, written.Count);
        return false;
    }
}
