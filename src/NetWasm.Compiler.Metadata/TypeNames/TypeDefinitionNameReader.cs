// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

internal sealed class TypeDefinitionNameReader : ITypeDefinitionNameReader
{
    public (string Namespace, string Name) Read(MetadataReader reader, DefinitionNames names, TypeDefinitionHandle handle)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(names);
        var definition = reader.GetTypeDefinition(handle);
        var name = names.Of(handle, reader.GetString(definition.Name));
        var declaringType = definition.GetDeclaringType();
        if (declaringType.IsNil) return (reader.GetString(definition.Namespace), name);
        var (typeNamespace, declaringName) = Read(reader, names, declaringType);
        return (typeNamespace, declaringName + "+" + name);
    }
}
