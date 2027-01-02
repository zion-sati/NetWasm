// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

/// <summary>
/// The definitions of one kind in a compilation. After an edit it is the table of an earlier compilation, with the definitions of
/// the assemblies that changed since beside it.
/// </summary>
public sealed class DefinitionTable<T>
    where T : class
{
    private readonly FrozenDictionary<EntityKey, T> _all;
    private readonly ReplacedDefinitions? _replaced;
    private readonly Dictionary<EntityKey, T>? _remaining;

    public DefinitionTable(FrozenDictionary<EntityKey, T> all) : this(all, null, null)
    {
    }

    private DefinitionTable(FrozenDictionary<EntityKey, T> all, ReplacedDefinitions? replaced, Dictionary<EntityKey, T>? remaining)
    {
        ArgumentNullException.ThrowIfNull(all);
        _all = all;
        _replaced = replaced;
        _remaining = remaining;
    }

    internal static DefinitionTable<T> Empty { get; } = new(FrozenDictionary<EntityKey, T>.Empty);

    // Built once, then only read by every worker: frozen maps look up without a tree walk. As building an immutable one does,
    // it refuses a duplicate key.
    internal static DefinitionTable<T> Of(IEnumerable<T> definitions, Func<T, EntityKey> key) =>
        new(Index(definitions, key).ToFrozenDictionary());

    internal bool TryGetValue(EntityKey key, [MaybeNullWhen(false)] out T definition) => (_replaced is { } replaced && replaced.Has(key.Assembly.Name)
        ? replaced.Definitions.TryGetValue(key, out definition)
        : _all.TryGetValue(key, out definition)) || _remaining is not null && _remaining.TryGetValue(key, out definition);

    // This table with definitions that no assembly has any more.
    internal DefinitionTable<T> And(IEnumerable<T> definitions, Func<T, EntityKey> key) => new(_all, _replaced, Index(definitions, key));

    // The table this one was made with, but for the assemblies, which have the given definitions and no others. One with the key of
    // another assembly is a duplicate of that one's, or names nothing.
    internal DefinitionTable<T> With(IReadOnlyList<string> assemblies, IEnumerable<T> definitions, Func<T, EntityKey> key)
    {
        var replaced = new ReplacedDefinitions([.. assemblies], Index(definitions, key));
        return replaced.Definitions.Keys.FirstOrDefault(own => !replaced.Has(own.Assembly.Name)) is { Assembly.Name: not null } foreign
            ? throw new ArgumentException($"'{foreign}' is a definition of an assembly that was not replaced", nameof(definitions))
            : new(_all, replaced, null);
    }

    private static Dictionary<EntityKey, T> Index(IEnumerable<T> definitions, Func<T, EntityKey> key)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(key);
        var index = new Dictionary<EntityKey, T>();
        foreach (var definition in definitions) index.Add(key(definition), definition);
        return index;
    }

    // An edit replaces one assembly or a few, so their names are compared one by one.
    private sealed class ReplacedDefinitions(string[] assemblies, Dictionary<EntityKey, T> definitions)
    {
        public Dictionary<EntityKey, T> Definitions { get; } = definitions;

        internal bool Has(string assembly)
        {
            foreach (var name in assemblies)
            {
                if (name == assembly) return true;
            }
            return false;
        }
    }
}
