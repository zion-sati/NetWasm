// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

/// <summary>A compilation's types by assembly and full name. After an edit as <see cref="DefinitionTable{T}"/>.</summary>
public sealed class TypeNameTable
{
    private readonly FrozenDictionary<(string Assembly, string FullName), TypeDefinitionModel> _all;
    private readonly FrozenSet<string> _assemblies;
    // The types of each assembly that changed since.
    private readonly Dictionary<string, Dictionary<string, TypeDefinitionModel>> _replaced;
    // The types that no assembly has any more.
    private readonly Dictionary<(string Assembly, string FullName), TypeDefinitionModel>? _remaining;

    private TypeNameTable(FrozenDictionary<(string Assembly, string FullName), TypeDefinitionModel> all, FrozenSet<string> assemblies,
        Dictionary<string, Dictionary<string, TypeDefinitionModel>> replaced, Dictionary<(string Assembly, string FullName), TypeDefinitionModel>? remaining)
    {
        _all = all;
        _assemblies = assemblies;
        _replaced = replaced;
        _remaining = remaining;
    }

    public static TypeNameTable Empty { get; } = Of([]);

    // A duplicate is refused.
    public static TypeNameTable Of(IEnumerable<TypeDefinitionModel> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        var index = new Dictionary<(string Assembly, string FullName), TypeDefinitionModel>();
        foreach (var type in types) index.Add((type.Key.Assembly.Name, type.FullName), type);
        return new(index.ToFrozenDictionary(), index.Keys.Select(static key => key.Assembly).ToFrozenSet(StringComparer.Ordinal), [], null);
    }

    internal bool TryGetValue(string assembly, string fullName, [MaybeNullWhen(false)] out TypeDefinitionModel type) =>
        (_replaced.Count != 0 && _replaced.TryGetValue(assembly, out var own)
            ? own.TryGetValue(fullName, out type)
            : _all.TryGetValue((assembly, fullName), out type)) || _remaining is not null && _remaining.TryGetValue((assembly, fullName), out type);

    internal TypeNameTable And(IEnumerable<TypeDefinitionModel> types) =>
        new(_all, _assemblies, _replaced, types.ToDictionary(static type => (type.Key.Assembly.Name, type.FullName)));

    /// <summary>Whether the assembly defines any type.</summary>
    internal bool HasTypesOf(string assembly) => _replaced.TryGetValue(assembly, out var own) ? own.Count != 0 : _assemblies.Contains(assembly);

    internal TypeNameTable With(IReadOnlyList<string> assemblies, IEnumerable<TypeDefinitionModel> types)
    {
        var replaced = assemblies.ToDictionary(static name => name, static _ => new Dictionary<string, TypeDefinitionModel>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var type in types) replaced[type.Key.Assembly.Name].Add(type.FullName, type);
        return new(_all, _assemblies, replaced, null);
    }
}
