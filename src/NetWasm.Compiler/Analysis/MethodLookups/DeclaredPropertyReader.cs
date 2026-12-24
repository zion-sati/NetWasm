// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// Each property by its first accessor: a property is public when an accessor is, and static as its accessors are.
internal sealed class DeclaredPropertyReader(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IDeclaredMethodResolver declaredMethods,
    IMetadataPropertyAccessorResolver propertyAccessors) : IDeclaredPropertyReader
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IDeclaredMethodResolver _declaredMethods = declaredMethods ??
        throw new ArgumentNullException(nameof(declaredMethods));
    private readonly IMetadataPropertyAccessorResolver _propertyAccessors = propertyAccessors ??
        throw new ArgumentNullException(nameof(propertyAccessors));

    public ImmutableArray<LookupMember> Read(CliTypeIdentity type, MemberLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(lookup);
        var found = ImmutableArray.CreateBuilder<LookupMember>();
        var seen = new HashSet<EntityKey>();
        foreach (var definition in _typeDefinitions.ResolveTypeIdentity(type).Methods.Select(_methods.GetMethod))
        {
            if (definition.Name != $"get_{lookup.Name}" && definition.Name != $"set_{lookup.Name}")
            {
                continue;
            }
            var accessor = _declaredMethods.Resolve(type, definition);
            if (_propertyAccessors.Resolve(accessor) is not { } property || property.Definition.Name != lookup.Name ||
                !seen.Add(property.Definition.Key))
            {
                continue;
            }
            var accessors = new[] { property.Getter, property.Setter }.OfType<MethodInstanceModel>().ToArray();
            var isStatic = accessors[0].Definition.IsStatic;
            if ((lookup.Flags & (isStatic ? LookupFlags.Static : LookupFlags.Instance)) == 0 ||
                (lookup.Flags & (accessors.Any(candidate => candidate.Definition.IsPublic) ? LookupFlags.Public : LookupFlags.NonPublic)) == 0)
            {
                continue;
            }
            found.Add(LookupMember.Of(type, accessors[0], isStatic || accessors.All(candidate => candidate.Definition.IsPrivate),
                property.PropertyType, property.IndexParameterTypes));
        }
        return found.ToImmutable();
    }
}
