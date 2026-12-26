// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class ImageDefinitionReader : IImageDefinitionReader
{
    private readonly IDefinitionNamerFactory _names;
    private readonly IDefinitionIdentityReader _identities;

    public ImageDefinitionReader(IDefinitionNamerFactory names, IDefinitionIdentityReader identities)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    }

    public IReadOnlyDictionary<int, ImageDefinition> Read(MetadataReader reader, IOrdinalOwnerFinder owners) =>
        _identities.Read(reader, _names.Create(reader, owners));
}
