// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

internal sealed class AttributeTypeNameReader : IAttributeTypeNameReader
{
    private readonly ITypeDefinitionNameReader _definitions;

    public AttributeTypeNameReader(ITypeDefinitionNameReader definitions)
    {
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    }

    public string? Read(MetadataReader reader, EntityHandle constructor)
    {
        ArgumentNullException.ThrowIfNull(reader);
        // A custom attribute's constructor is a MemberRef or a MethodDef (ECMA-335 II.22.10).
        var type = constructor.Kind == HandleKind.MemberReference
            ? reader.GetMemberReference((MemberReferenceHandle)constructor).Parent
            : reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType();
        return type.Kind switch
        {
            HandleKind.TypeReference => ReferenceName(reader, (TypeReferenceHandle)type),
            HandleKind.TypeDefinition => DefinitionName(reader, (TypeDefinitionHandle)type),
            HandleKind.MethodDefinition => DefinitionName(reader, reader.GetMethodDefinition((MethodDefinitionHandle)type).GetDeclaringType()),
            _ => null,
        };
    }

    private string DefinitionName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var (typeNamespace, name) = _definitions.Read(reader, DefinitionNames.Image, handle);
        return Qualify(typeNamespace, name);
    }

    private static string ReferenceName(MetadataReader reader, TypeReferenceHandle handle)
    {
        var reference = reader.GetTypeReference(handle);
        return Qualify(reader.GetString(reference.Namespace), reader.GetString(reference.Name));
    }

    private static string Qualify(string typeNamespace, string name) =>
        string.IsNullOrEmpty(typeNamespace) ? name : $"{typeNamespace}.{name}";
}
