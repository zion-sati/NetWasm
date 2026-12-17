// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class CustomAttributeDescriptorReader(
    ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> sources,
    ITypeDefinitionResolver definitions,
    IMetadataSignatureTypeResolver signatures) : CustomAttributeDescriptions(signatures), ICustomAttributeDescriptorReader
{
    public ImmutableArray<CustomAttributeDescriptor> Read(CliTypeIdentity type)
    {
        var definition = definitions.ResolveTypeIdentity(type);
        var source = sources[definition.Key.Assembly];
        var target = source.Reader.GetTypeDefinition(
            (TypeDefinitionHandle)MetadataTokens.Handle(definition.Key.MetadataToken));
        return Describe(source, target.GetCustomAttributes(), new CliGenericContext(type.TypeArguments, []));
    }
}

internal sealed class FieldAttributeDescriptorReader(
    ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> sources,
    IMetadataSignatureTypeResolver signatures) : CustomAttributeDescriptions(signatures), IFieldAttributeDescriptorReader
{
    public ImmutableArray<CustomAttributeDescriptor> Read(EntityKey field, string attributeFullName)
    {
        ArgumentException.ThrowIfNullOrEmpty(attributeFullName);
        var source = sources[field.Assembly];
        var definition = source.Reader.GetFieldDefinition((FieldDefinitionHandle)MetadataTokens.Handle(field.MetadataToken));
        return Describe(source, definition.GetCustomAttributes(), new CliGenericContext([], []), attributeFullName);
    }
}

internal sealed class PropertyAttributeDescriptorReader(
    ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> sources,
    IMetadataSignatureTypeResolver signatures) : CustomAttributeDescriptions(signatures), IPropertyAttributeDescriptorReader
{
    public ImmutableArray<CustomAttributeDescriptor> Read(EntityKey declaration, CliGenericContext context)
    {
        var source = sources[declaration.Assembly];
        var definition = source.Reader.GetPropertyDefinition(
            (PropertyDefinitionHandle)MetadataTokens.Handle(declaration.MetadataToken));
        return Describe(source, definition.GetCustomAttributes(), context);
    }
}

// The attributes an assembly's module declares on itself, read once per module.
internal sealed class ModuleAttributeDescriptorReader(
    ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> sources,
    IMetadataSignatureTypeResolver signatures) : CustomAttributeDescriptions(signatures), IModuleAttributeDescriptorReader
{
    private readonly ConcurrentDictionary<AssemblyIdentity, ImmutableArray<CustomAttributeDescriptor>> _all = new();

    public ImmutableArray<CustomAttributeDescriptor> Read(AssemblyIdentity assembly) =>
        _all.GetOrAdd(assembly, owner => Describe(sources[owner],
            sources[owner].Reader.GetModuleDefinition().GetCustomAttributes(), new CliGenericContext([], [])));
}

// The attributes an assembly declares on itself.
internal sealed class AssemblyAttributeDescriptorReader(
    ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot> sources,
    IMetadataSignatureTypeResolver signatures) : CustomAttributeDescriptions(signatures), IAssemblyAttributeDescriptorReader
{
    // Every attribute, read once per assembly: each query taking more than one type filters the same list.
    private readonly ConcurrentDictionary<AssemblyIdentity, ImmutableArray<CustomAttributeDescriptor>> _all = new();

    public ImmutableArray<CustomAttributeDescriptor> Read(AssemblyIdentity assembly, string? attributeFullName)
    {
        if (attributeFullName is null)
        {
            return _all.GetOrAdd(assembly, owner => Describe(sources[owner],
                sources[owner].Reader.GetAssemblyDefinition().GetCustomAttributes(), new CliGenericContext([], [])));
        }
        ArgumentException.ThrowIfNullOrEmpty(attributeFullName);
        var source = sources[assembly];
        return Describe(
            source,
            source.Reader.GetAssemblyDefinition().GetCustomAttributes(),
            new CliGenericContext([], []),
            attributeFullName);
    }
}

// Describes a handle collection's attributes: each one's owner, token, constructor and type.
internal abstract class CustomAttributeDescriptions(IMetadataSignatureTypeResolver signatures)
{
    private protected ImmutableArray<CustomAttributeDescriptor> Describe(
        MetadataAssemblySnapshot source,
        CustomAttributeHandleCollection attributes,
        CliGenericContext context,
        string? attributeFullName = null)
    {
        var results = ImmutableArray.CreateBuilder<CustomAttributeDescriptor>();
        foreach (var handle in attributes)
        {
            var attribute = source.Reader.GetCustomAttribute(handle);
            // SRM validates the CustomAttributeType coded index and exposes
            // only MethodDefinition or MemberReference constructor handles.
            var constructor = attribute.Constructor;
            EntityHandle declaringType = constructor.Kind == HandleKind.MethodDefinition
                ? source.Reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType()
                : source.Reader.GetMemberReference((MemberReferenceHandle)constructor).Parent;
            if (attributeFullName is not null && MetadataName(source.Reader, declaringType) is { } name &&
                name != attributeFullName)
            {
                continue;
            }
            results.Add(new(source.Identity, MetadataTokens.GetToken(handle),
                MetadataTokens.GetToken(attribute.Constructor), signatures.Resolve(source, declaringType, context), context));
        }
        return results.ToImmutable();
    }

    // A type definition's or reference's namespace-qualified name as metadata spells it (nested types have no
    // namespace); null for a type specification, whose type is resolved to be compared.
    private static string? MetadataName(MetadataReader reader, EntityHandle type) => type.Kind switch
    {
        HandleKind.TypeDefinition => Qualified(reader, reader.GetTypeDefinition((TypeDefinitionHandle)type).Namespace,
            reader.GetTypeDefinition((TypeDefinitionHandle)type).Name),
        HandleKind.TypeReference => Qualified(reader, reader.GetTypeReference((TypeReferenceHandle)type).Namespace,
            reader.GetTypeReference((TypeReferenceHandle)type).Name),
        _ => null,
    };

    // A nil namespace reads as the empty string, as the global namespace's is.
    private static string Qualified(MetadataReader reader, StringHandle ns, StringHandle name)
    {
        var space = reader.GetString(ns);
        return space.Length == 0 ? reader.GetString(name) : space + "." + reader.GetString(name);
    }
}
