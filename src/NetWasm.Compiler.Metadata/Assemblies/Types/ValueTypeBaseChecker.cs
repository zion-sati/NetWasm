// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

internal sealed class ValueTypeBaseChecker : IValueTypeBaseChecker
{
    public bool Check(MetadataReader reader, EntityHandle baseType)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (baseType.IsNil) return false;
        return baseType.Kind switch
        {
            HandleKind.TypeReference => reader.GetTypeReference((TypeReferenceHandle)baseType) is var reference &&
                IsValueTypeBase(reference.Namespace, reference.Name),
            HandleKind.TypeDefinition => reader.GetTypeDefinition((TypeDefinitionHandle)baseType) is var definition &&
                IsValueTypeBase(definition.Namespace, definition.Name),
            _ => false,
        };

        bool IsValueTypeBase(StringHandle typeNamespace, StringHandle name) =>
            reader.StringComparer.Equals(typeNamespace, "System") &&
            (reader.StringComparer.Equals(name, "ValueType") || reader.StringComparer.Equals(name, "Enum"));
    }
}
