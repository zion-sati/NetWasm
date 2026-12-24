// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

internal sealed class PropertyDefinitionReader : IPropertyDefinitionReader
{
    public PropertyDefinitionModel Read(AssemblyDefinitionTables tables, EntityKey declaringType, PropertyDefinitionHandle handle)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var property = tables.Reader.GetPropertyDefinition(handle);
        var signature = property.DecodeSignature(tables.Signatures, genericContext: null);
        var accessors = property.GetAccessors();
        return new(new EntityKey(tables.Identity, MetadataTokens.GetToken(handle)), declaringType,
            tables.Reader.GetString(property.Name), signature.ReturnType, signature.ParameterTypes, Accessor(accessors.Getter),
            Accessor(accessors.Setter));

        EntityKey? Accessor(MethodDefinitionHandle accessor) =>
            accessor.IsNil ? null : new EntityKey(tables.Identity, MetadataTokens.GetToken(accessor));
    }
}
