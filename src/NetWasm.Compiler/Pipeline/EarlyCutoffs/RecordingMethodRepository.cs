// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The methods of a program, which writes down those that were asked for.</summary>
internal sealed class RecordingMethodRepository(IMethodRepository inner, ISet<EntityKey> asked) : IMethodRepository
{
    private readonly IMethodRepository _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ISet<EntityKey> _asked = asked ?? throw new ArgumentNullException(nameof(asked));

    public MethodDefinitionModel GetMethod(EntityKey key)
    {
        _asked.Add(key);
        return _inner.GetMethod(key);
    }
}
