// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IBaseTypeChainReader
{
    // The definition of the type and of each of its base types, the type first and System.Object last. Read as the
    // caller goes, so a caller that stops early resolves no further.
    IEnumerable<EntityKey> Read(CliTypeIdentity type);
}

internal sealed class BaseTypeChainReader(IBaseTypeResolver baseTypes, ITypeDefinitionResolver typeDefinitions) : IBaseTypeChainReader
{
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public IEnumerable<EntityKey> Read(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Chain(type);
    }

    private IEnumerable<EntityKey> Chain(CliTypeIdentity type)
    {
        for (CliTypeIdentity? current = type; current is not null; current = _baseTypes.Resolve(current))
        {
            yield return _typeDefinitions.ResolveTypeIdentity(current).Key;
        }
    }
}
