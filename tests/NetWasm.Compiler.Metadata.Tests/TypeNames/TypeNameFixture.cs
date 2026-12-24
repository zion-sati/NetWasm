// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.Tests.TypeNames;

// A module's metadata as a test adds it.
internal static class TypeNameFixture
{
    internal static MetadataReaderProvider Read(Action<MetadataBuilder> add, int methodBodies = 0)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Names.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        add(metadata);
        var image = new BlobBuilder();
        new MetadataRootBuilder(metadata).Serialize(image, methodBodies, 0);
        return MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray());
    }

    internal static TypeDefinitionHandle Define(this MetadataBuilder metadata, string typeNamespace, string name,
        EntityHandle baseType = default, TypeDefinitionHandle declaring = default)
    {
        var type = metadata.AddTypeDefinition(TypeAttributes.Public, metadata.GetOrAddString(typeNamespace), metadata.GetOrAddString(name),
            baseType, default, default);
        if (!declaring.IsNil) metadata.AddNestedType(type, declaring);
        return type;
    }

    internal static TypeReferenceHandle Refer(this MetadataBuilder metadata, EntityHandle scope, string typeNamespace, string name) =>
        metadata.AddTypeReference(scope, metadata.GetOrAddString(typeNamespace), metadata.GetOrAddString(name));
}
