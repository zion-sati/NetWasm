// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

internal sealed class AttributeFinder : IAttributeFinder
{
    private readonly IAttributeTypeNameReader _names;

    public AttributeFinder(IAttributeTypeNameReader names)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
    }

    public CustomAttribute? Find(MetadataReader reader, CustomAttributeHandleCollection attributes, string typeName)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(typeName);
        foreach (var handle in attributes)
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (_names.Read(reader, attribute.Constructor) == typeName) return attribute;
        }
        return null;
    }
}
