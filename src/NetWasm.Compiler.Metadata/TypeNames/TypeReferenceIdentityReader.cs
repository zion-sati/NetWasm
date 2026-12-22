// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TypeNames;

internal sealed class TypeReferenceIdentityReader : ITypeReferenceIdentityReader
{
    public (AssemblyIdentity Assembly, string FullName) Read(MetadataReader reader, TypeReferenceHandle handle, AssemblyIdentity source)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var reference = reader.GetTypeReference(handle);
        var typeName = reader.GetString(reference.Name);
        if (reference.ResolutionScope.Kind == HandleKind.TypeReference)
        {
            var (assembly, declaringName) = Read(reader, (TypeReferenceHandle)reference.ResolutionScope, source);
            return (assembly, declaringName + "+" + typeName);
        }
        var typeNamespace = reader.GetString(reference.Namespace);
        var fullName = string.IsNullOrEmpty(typeNamespace) ? typeName : $"{typeNamespace}.{typeName}";
        return reference.ResolutionScope.Kind == HandleKind.AssemblyReference
            ? (new AssemblyIdentity(reader.GetString(
                reader.GetAssemblyReference((AssemblyReferenceHandle)reference.ResolutionScope).Name)), fullName)
            : (source, fullName);
    }
}
