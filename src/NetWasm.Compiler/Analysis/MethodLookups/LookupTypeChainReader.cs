// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal sealed class LookupTypeChainReader(IBaseTypeResolver baseTypes) : ILookupTypeChainReader
{
    private readonly IBaseTypeResolver _baseTypes = baseTypes ??
        throw new ArgumentNullException(nameof(baseTypes));

    public IEnumerable<CliTypeIdentity> Read(CliTypeIdentity runtimeType)
    {
        ArgumentNullException.ThrowIfNull(runtimeType);
        return Walk(runtimeType);
    }

    private IEnumerable<CliTypeIdentity> Walk(CliTypeIdentity runtimeType)
    {
        for (CliTypeIdentity? type = runtimeType; type is not null; type = _baseTypes.Resolve(type))
        {
            if (type.Shape is CliTypeShape.Primitive or CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            {
                yield return type;
            }
        }
    }
}
