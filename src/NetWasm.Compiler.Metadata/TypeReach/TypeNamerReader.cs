// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeReach;

internal sealed class TypeNamerReader(ITypeEntityReader entities, INamedTypeReader names) : ITypeNamerReader
{
    private readonly ITypeEntityReader _entities = entities ?? throw new ArgumentNullException(nameof(entities));
    private readonly INamedTypeReader _names = names ?? throw new ArgumentNullException(nameof(names));

    public ILookup<NamedType, NamedType> Read(ManagedAssembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var read = new Dictionary<EntityHandle, IReadOnlyCollection<NamedType>>();
        var pairs = new List<(NamedType Named, NamedType Namer)>();
        foreach (var type in assembly.Reader.TypeDefinitions)
        {
            var namer = _names.Read(assembly, type).Single();
            foreach (var entity in _entities.Read(assembly, type))
            {
                if (!read.TryGetValue(entity, out var named)) read.Add(entity, named = _names.Read(assembly, entity));
                pairs.AddRange(named.Select(name => (name, namer)));
            }
        }

        return pairs.ToLookup(static pair => pair.Named, static pair => pair.Namer);
    }
}
