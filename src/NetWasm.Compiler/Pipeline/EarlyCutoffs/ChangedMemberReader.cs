// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class ChangedMemberReader : IChangedMemberReader
{
    public IEnumerable<ChangedMember> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        foreach (var assembly in request.Inputs.Changes.Assemblies)
        {
            if (assembly.IsExtensionMarkMoved)
                yield return new(new(MemberLookupKind.ExtensionMark, assembly.Name), $"{assembly.Name} got its first extension method or lost its last");
            // Only new code can ask a new type for a member, and only code that went asked one that is gone.
            var added = assembly.Added.ToHashSet();
            var removed = assembly.Removed.Select(static definition => definition.Token).ToHashSet();
            foreach (var definition in assembly.Removed.Where(definition => definition.Owner == definition.Token || !removed.Contains(definition.Owner)))
            {
                if (KindOf(definition.Token) is { } kind) yield return new(new(kind, definition.Name), $"{definition} was removed");
            }
            foreach (var (tokens, change) in new[] { (assembly.Added, "is new"), (assembly.Returned, "is back") })
            {
                foreach (var token in tokens)
                {
                    if (KindOf(token) is not { } kind) continue;
                    var definition = new EntityKey(new(assembly.Name), token);
                    if (kind == MemberLookupKind.Type)
                    {
                        yield return new(new(kind, metadata.Types.GetTypeDefinition(definition).Name), $"{metadata.Symbols.Format(definition)} {change}");
                        continue;
                    }
                    var (owner, name) = Named(kind, definition, request.Metadata, metadata);
                    if (!added.Contains(owner.MetadataToken)) yield return new(new(kind, name), $"{metadata.Symbols.Format(owner)}.{name} {change}");
                }
            }
            foreach (var type in assembly.Reannotated.Where(static token => KindOf(token) == MemberLookupKind.Type).Select(token => new EntityKey(new(assembly.Name), token)))
                yield return new(new(MemberLookupKind.Annotations, metadata.Types.GetTypeDefinition(type).Name), $"the annotations of {metadata.Symbols.Format(type)} moved");
        }
    }

    private static MemberLookupKind? KindOf(int token) => MetadataTokens.EntityHandle(token).Kind switch
    {
        HandleKind.FieldDefinition => MemberLookupKind.Field,
        HandleKind.MethodDefinition => MemberLookupKind.Method,
        HandleKind.PropertyDefinition => MemberLookupKind.Property,
        HandleKind.TypeDefinition => MemberLookupKind.Type,
        _ => null,
    };

    private static (EntityKey Owner, string Name) Named(MemberLookupKind kind, EntityKey member, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        switch (kind)
        {
            case MemberLookupKind.Field:
                var field = metadata.Fields.GetField(member);
                return (field.DeclaringType, field.Name);
            case MemberLookupKind.Method:
                var method = metadata.Methods.GetMethod(member);
                return (method.DeclaringType, method.Name);
            default:
                var property = snapshot.Assemblies.Single(assembly => assembly.Identity == member.Assembly).Properties[member.MetadataToken];
                return (property.DeclaringType, property.Name);
        }
    }
}
