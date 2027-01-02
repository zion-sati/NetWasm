// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.TypeReach;

internal sealed class NamedTypeReader(ITypeDefinitionNameReader definitions, ITypeReferenceIdentityReader references) : INamedTypeReader
{
    private readonly ITypeDefinitionNameReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ITypeReferenceIdentityReader _references = references ?? throw new ArgumentNullException(nameof(references));

    public IReadOnlyCollection<NamedType> Read(ManagedAssembly assembly, EntityHandle entity)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var types = new NamedTypeCollector(assembly, _definitions, _references);
        try
        {
            types.Add(entity);
        }
        catch (BadImageFormatException)
        {
            // An operand of a body that is no CIL (TypeEntityReader) may be no row of its table.
        }

        return types.Named;
    }
}
