// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

internal sealed class InlineArrayLengthReader : IInlineArrayLengthReader
{
    private readonly IAttributeTypeNameReader _names;

    public InlineArrayLengthReader(IAttributeTypeNameReader names)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
    }

    public int Read(MetadataReader reader, TypeDefinition definition, EntityKey type)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var length = 0;
        foreach (var handle in definition.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (_names.Read(reader, attribute.Constructor) != "System.Runtime.CompilerServices.InlineArrayAttribute") continue;
            if (length != 0) throw new BadImageFormatException($"type '{type}' has multiple InlineArray attributes");
            var value = reader.GetBlobReader(attribute.Value);
            if (value.ReadUInt16() != 1)
                throw new BadImageFormatException($"type '{type}' has an invalid InlineArray attribute prolog");
            length = value.ReadInt32();
            if (length <= 0 || value.ReadUInt16() != 0 || value.RemainingBytes != 0)
                throw new BadImageFormatException($"type '{type}' has an invalid InlineArray length or named arguments");
        }
        return length;
    }
}
