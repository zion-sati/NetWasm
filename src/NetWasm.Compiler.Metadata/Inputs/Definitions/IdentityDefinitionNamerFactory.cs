// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class IdentityDefinitionNamerFactory : IDefinitionNamerFactory
{
    private readonly IGeneratedNameOrdinalRewriter _names;
    private readonly ISignatureContentWriter _signatures;
    private readonly IEntityFingerprinterFactory _entities;

    public IdentityDefinitionNamerFactory(IGeneratedNameOrdinalRewriter names, ISignatureContentWriter signatures,
        IEntityFingerprinterFactory entities)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
    }

    public IDefinitionNamer Create(MetadataReader reader, IOrdinalOwnerFinder owners) =>
        new IdentityDefinitionNamer(reader, owners, _names, _signatures, _entities);
}
