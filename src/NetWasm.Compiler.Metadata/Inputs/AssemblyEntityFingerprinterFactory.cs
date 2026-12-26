// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Inputs;

internal sealed class AssemblyEntityFingerprinterFactory : IAssemblyEntityFingerprinterFactory
{
    private readonly IEntityFingerprinterFactory _entities;

    public AssemblyEntityFingerprinterFactory(IEntityFingerprinterFactory entities)
    {
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
    }

    public IEntityFingerprinter Create(ManagedAssembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return _entities.Create(assembly.Reader, new TokenDefinitionNamer(assembly.Tokens), assembly.Names);
    }
}
