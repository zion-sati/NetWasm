// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>Finds the methods of one image's generated names, reading each type's bodies once.</summary>
internal sealed class OrdinalOwnerFinder : IOrdinalOwnerFinder
{
    private readonly PEReader _image;
    private readonly MetadataReader _reader;
    private readonly IMethodOrdinalReader _ordinals;
    private readonly Dictionary<TypeDefinitionHandle, IReadOnlyDictionary<int, MethodDefinitionHandle>> _methods = [];

    public OrdinalOwnerFinder(PEReader image, MetadataReader reader, IMethodOrdinalReader ordinals)
    {
        _image = image ?? throw new ArgumentNullException(nameof(image));
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _ordinals = ordinals ?? throw new ArgumentNullException(nameof(ordinals));
    }

    public MethodDefinitionHandle Find(TypeDefinitionHandle type, int ordinal)
    {
        var owner = type;
        while (_reader.GetTypeDefinition(owner) is var definition && definition.GetDeclaringType() is { IsNil: false } declaring &&
            _reader.GetString(definition.Name).StartsWith('<'))
        {
            owner = declaring;
        }
        if (!_methods.TryGetValue(owner, out var methods)) _methods[owner] = methods = _ordinals.Read(_image, _reader, owner);
        return methods.GetValueOrDefault(ordinal);
    }
}
