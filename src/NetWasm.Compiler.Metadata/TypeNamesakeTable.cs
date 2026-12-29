// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

/// <summary>A compilation's types by full name alone, in the order of their assemblies. After an edit as <see cref="DefinitionTable{T}"/>.</summary>
public sealed class TypeNamesakeTable
{
    private readonly FrozenDictionary<string, ImmutableArray<TypeDefinitionModel>> _all;
    // The names that a type of an assembly that changed since has or had, each with all its types.
    private readonly Dictionary<string, ImmutableArray<TypeDefinitionModel>> _replaced;

    private TypeNamesakeTable(FrozenDictionary<string, ImmutableArray<TypeDefinitionModel>> all, Dictionary<string, ImmutableArray<TypeDefinitionModel>> replaced)
    {
        _all = all;
        _replaced = replaced;
    }

    public static TypeNamesakeTable Empty { get; } = Of([]);

    // Types by full name, in their given order. With the assemblies, a type that an alias
    // places in another assembly is found there only, not also under the alias.
    public static TypeNamesakeTable Of(IEnumerable<TypeDefinitionModel> types, IReadOnlyDictionary<string, MetadataAssemblySnapshot>? assemblies = null) => new(
        Own(types, assemblies)
            .GroupBy(static type => type.FullName, StringComparer.Ordinal)
            .ToFrozenDictionary(static group => group.Key, static group => group.ToImmutableArray(), StringComparer.Ordinal), []);

    internal ImmutableArray<TypeDefinitionModel> Find(string fullName) => _replaced.Count != 0 && _replaced.TryGetValue(fullName, out var own)
        ? own
        : _all.GetValueOrDefault(fullName, []);

    // Gone are the types the assemblies had, and types those they have, both in the order of the assemblies.
    internal TypeNamesakeTable With(IEnumerable<TypeDefinitionModel> gone, IEnumerable<TypeDefinitionModel> types,
        IReadOnlyDictionary<string, MetadataAssemblySnapshot> assemblies, IReadOnlyDictionary<string, int> order)
    {
        var last = gone.ToHashSet(ReferenceEqualityComparer.Instance);
        var now = Own(types, assemblies).ToLookup(static type => type.FullName, StringComparer.Ordinal);
        return new(_all, last.Cast<TypeDefinitionModel>().Select(static type => type.FullName).Concat(now.Select(static group => group.Key))
            .Distinct(StringComparer.Ordinal).ToDictionary(static name => name, name => _all.GetValueOrDefault(name, []).Where(type => !last.Contains(type))
                .Concat(now[name]).OrderBy(type => order[type.Key.Assembly.Name]).ToImmutableArray(), StringComparer.Ordinal));
    }

    private static IEnumerable<TypeDefinitionModel> Own(IEnumerable<TypeDefinitionModel> types, IReadOnlyDictionary<string, MetadataAssemblySnapshot>? assemblies)
    {
        ArgumentNullException.ThrowIfNull(types);
        return types.Where(type => assemblies is null ||
            !assemblies.TryGetValue(type.Key.Assembly.Name, out var source) ||
            source.AssemblyIdentityAliases.Canonicalize(type.Key.Assembly, type.FullName) == type.Key.Assembly);
    }
}
