// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

internal sealed class FeatureSwitchNameReader : IFeatureSwitchNameReader
{
    private readonly IAttributeFinder _attributes;

    public FeatureSwitchNameReader(IAttributeFinder attributes)
    {
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
    }

    public string? Read(MetadataReader reader, PropertyDefinition property)
    {
        ArgumentNullException.ThrowIfNull(reader);
        if (_attributes.Find(reader, property.GetCustomAttributes(),
                "System.Diagnostics.CodeAnalysis.FeatureSwitchDefinitionAttribute") is not { } attribute)
        {
            return null;
        }
        // Its one constructor argument, a string.
        var value = reader.GetBlobReader(attribute.Value);
        return value.ReadUInt16() == 1 ? value.ReadSerializedString() : null;
    }
}
