// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The methods of an edited program for what the last compile left, which may name one that the edit removed.</summary>
internal sealed class RemainingMethodRepository(IMethodRepository inner, IReadOnlyDictionary<EntityKey, RemovedDefinition> removed) : IMethodRepository
{
    private readonly IMethodRepository _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IReadOnlyDictionary<EntityKey, RemovedDefinition> _removed = removed ?? throw new ArgumentNullException(nameof(removed));

    public MethodDefinitionModel GetMethod(EntityKey key) => _removed.TryGetValue(key, out var gone) ? throw new RemovedDefinitionException(gone) : _inner.GetMethod(key);
}
