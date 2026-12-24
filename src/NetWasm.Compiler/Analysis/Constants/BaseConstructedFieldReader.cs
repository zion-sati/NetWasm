// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class BaseConstructedFieldReader(IFieldRepository fields, IBaseTypeChainReader chains) : IBaseConstructedFieldReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public IEnumerable<EntityKey> Read(MethodInstanceModel baseConstructor, IEnumerable<EntityKey> fields)
    {
        ArgumentNullException.ThrowIfNull(baseConstructor);
        ArgumentNullException.ThrowIfNull(fields);
        var constructed = _chains.Read(baseConstructor.DeclaringType).ToHashSet();
        return fields.Where(field => constructed.Contains(_fields.GetField(field).DeclaringType));
    }
}
