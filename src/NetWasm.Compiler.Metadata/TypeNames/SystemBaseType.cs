// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

// Whether a type definition's base type is one of the System namespace's types with these names. A type without a base type, such
// as an interface, has a nil definition handle as its base.
internal static class SystemBaseType
{
    public static bool Is(MetadataReader reader, EntityHandle baseType, params ReadOnlySpan<string> names)
    {
        if (baseType.IsNil) return false;
        StringHandle typeNamespace;
        StringHandle name;
        switch (baseType.Kind)
        {
            case HandleKind.TypeReference:
                var reference = reader.GetTypeReference((TypeReferenceHandle)baseType);
                (typeNamespace, name) = (reference.Namespace, reference.Name);
                break;
            case HandleKind.TypeDefinition:
                var definition = reader.GetTypeDefinition((TypeDefinitionHandle)baseType);
                (typeNamespace, name) = (definition.Namespace, definition.Name);
                break;
            default:
                return false;
        }
        if (!reader.StringComparer.Equals(typeNamespace, "System")) return false;
        foreach (var expected in names)
        {
            if (reader.StringComparer.Equals(name, expected)) return true;
        }
        return false;
    }
}
