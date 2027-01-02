// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Inputs;

internal sealed class EntityFingerprinterFactory : IEntityFingerprinterFactory
{
    private readonly ISignatureContentWriter _signatures;

    public EntityFingerprinterFactory(ISignatureContentWriter signatures)
    {
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    }

    public IEntityFingerprinter Create(MetadataReader reader, IDefinitionNamer definitions, DefinitionNames names) =>
        new EntityFingerprinter(reader, definitions, names, _signatures);
}
