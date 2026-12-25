// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TypeReach;

// Walks from the types to those that name them, until it meets the entry assembly. An assembly's code is read only once
// one of the types met so far is defined or referred to there, which for a type nothing uses is its own assembly alone.
internal sealed class TypeReachChecker(ITypeNamerReader namers, INamedTypeReader names) : ITypeReachChecker
{
    private readonly ITypeNamerReader _namers = namers ?? throw new ArgumentNullException(nameof(namers));
    private readonly INamedTypeReader _names = names ?? throw new ArgumentNullException(nameof(names));

    public bool Reaches(MetadataCompilationSnapshot snapshot, IEnumerable<(ManagedAssembly Assembly, TypeDefinitionHandle Type)> types)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(types);
        // The core library names no type of another assembly.
        var assemblies = snapshot.Assemblies.Where(static assembly => assembly.Identity.Name != CoreLibrary.Name)
            .Select(assembly => new NamingAssembly(
                assembly.Identity,
                new(() => [.. assembly.Reader.TypeReferences.SelectMany(reference => _names.Read(assembly, reference))]),
                new(() => _namers.Read(assembly))))
            .ToImmutableArray();
        var met = new HashSet<NamedType>();
        var pending = new Queue<NamedType>();
        foreach (var (assembly, type) in types) Meet(_names.Read(assembly, type));
        while (pending.TryDequeue(out var type))
        {
            if (type.Assembly == snapshot.EntryAssemblyIdentity) return true;
            foreach (var assembly in assemblies) Meet(NamersOf(type, assembly));
        }

        return false;

        void Meet(IEnumerable<NamedType> found)
        {
            foreach (var type in found)
            {
                if (met.Add(type)) pending.Enqueue(type);
            }
        }
    }

    private static IEnumerable<NamedType> NamersOf(NamedType type, NamingAssembly assembly) =>
        type.Assembly == assembly.Identity || assembly.Referenced.Value.Contains(type) ? assembly.Namers.Value[type] : [];

    // An assembly, the types it refers to and its types that name each, read when the walk first asks for them.
    private sealed record NamingAssembly(
        AssemblyIdentity Identity, Lazy<HashSet<NamedType>> Referenced, Lazy<ILookup<NamedType, NamedType>> Namers);
}
