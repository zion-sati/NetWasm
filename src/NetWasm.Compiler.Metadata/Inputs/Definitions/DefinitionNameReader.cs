// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class DefinitionNameReader : IDefinitionNameReader
{
    public (string Name, TypeDefinitionHandle Type) Read(MetadataReader reader, EntityHandle definition)
    {
        ArgumentNullException.ThrowIfNull(reader);
        switch (definition.Kind)
        {
            case HandleKind.TypeDefinition:
                var type = (TypeDefinitionHandle)definition;
                return (reader.GetString(reader.GetTypeDefinition(type).Name), type);
            case HandleKind.MethodDefinition:
                var method = reader.GetMethodDefinition((MethodDefinitionHandle)definition);
                return (reader.GetString(method.Name), method.GetDeclaringType());
            case HandleKind.FieldDefinition:
                var field = reader.GetFieldDefinition((FieldDefinitionHandle)definition);
                return (reader.GetString(field.Name), field.GetDeclaringType());
            case HandleKind.PropertyDefinition:
                var property = reader.GetPropertyDefinition((PropertyDefinitionHandle)definition);
                return (reader.GetString(property.Name), property.GetDeclaringType());
            case HandleKind.EventDefinition:
                var @event = reader.GetEventDefinition((EventDefinitionHandle)definition);
                return (reader.GetString(@event.Name), @event.GetDeclaringType());
            default:
                throw new ArgumentException($"A {definition.Kind} is no definition.", nameof(definition));
        }
    }
}
