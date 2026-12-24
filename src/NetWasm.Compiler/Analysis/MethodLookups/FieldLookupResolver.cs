// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The most derived field of that name the flags find; a private or static one only on the type itself.
internal sealed class FieldLookupResolver(
    ILookupTypeChainReader chains,
    ITypeDefinitionResolver typeDefinitions,
    IFieldRepository fields) : IMemberLookupResolver
{
    private readonly ILookupTypeChainReader _chains = chains ??
        throw new ArgumentNullException(nameof(chains));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ??
        throw new ArgumentNullException(nameof(fields));

    public LookupAnswer Resolve(CliTypeIdentity runtimeType, MemberLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(runtimeType);
        ArgumentNullException.ThrowIfNull(lookup);
        foreach (var type in _chains.Read(runtimeType))
        {
            if (DeclareFields(type, lookup).FirstOrDefault(member => !member.OwnTypeOnly || type.Equals(runtimeType)) is { } found)
            {
                return new(found, false);
            }
            if ((lookup.Flags & LookupFlags.DeclaredOnly) != 0)
            {
                break;
            }
        }
        return default;
    }

    // The fields a class declares of the lookup's name, that its flags find.
    private ImmutableArray<LookupMember> DeclareFields(CliTypeIdentity type, MemberLookup lookup)
    {
        var found = ImmutableArray.CreateBuilder<LookupMember>();
        foreach (var definition in _typeDefinitions.ResolveTypeIdentity(type).Fields.Select(_fields.GetField))
        {
            if (definition.Name != lookup.Name ||
                (lookup.Flags & (definition.IsStatic ? LookupFlags.Static : LookupFlags.Instance)) == 0 ||
                (lookup.Flags & (definition.IsPublic ? LookupFlags.Public : LookupFlags.NonPublic)) == 0)
            {
                continue;
            }
            var field = new FieldInstanceModel(definition, type,
                definition.SignatureType.Substitute(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : []));
            found.Add(LookupMember.Of(type, field, definition.IsPrivate || definition.IsStatic));
        }
        return found.ToImmutable();
    }
}
