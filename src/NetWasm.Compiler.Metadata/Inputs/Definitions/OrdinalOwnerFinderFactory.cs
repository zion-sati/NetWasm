// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class OrdinalOwnerFinderFactory : IOrdinalOwnerFinderFactory
{
    private readonly IMethodOrdinalReader _ordinals;

    public OrdinalOwnerFinderFactory(IMethodOrdinalReader ordinals)
    {
        _ordinals = ordinals ?? throw new ArgumentNullException(nameof(ordinals));
    }

    public IOrdinalOwnerFinder Create(PEReader image, MetadataReader reader) => new OrdinalOwnerFinder(image, reader, _ordinals);
}
