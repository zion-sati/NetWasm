// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

internal sealed class EnumBaseChecker : IEnumBaseChecker
{
    public bool Check(MetadataReader reader, EntityHandle baseType)
    {
        ArgumentNullException.ThrowIfNull(reader);
        // A type without a base type, such as an interface, has a nil definition handle as its base.
        if (baseType.IsNil) return false;
        // System.Enum is a top-level type: a nested type has no namespace.
        return baseType.Kind switch
        {
            HandleKind.TypeReference => reader.GetTypeReference((TypeReferenceHandle)baseType) is var reference &&
                IsEnum(reference.Namespace, reference.Name),
            HandleKind.TypeDefinition => reader.GetTypeDefinition((TypeDefinitionHandle)baseType) is var definition &&
                IsEnum(definition.Namespace, definition.Name),
            _ => false,
        };

        bool IsEnum(StringHandle typeNamespace, StringHandle name) =>
            reader.StringComparer.Equals(typeNamespace, "System") && reader.StringComparer.Equals(name, "Enum");
    }
}
