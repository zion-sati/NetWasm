// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The fields of an edited program for what the last compile left, which may name one that the edit removed.</summary>
internal sealed class RemainingFieldRepository(IFieldRepository inner, IReadOnlyDictionary<EntityKey, RemovedDefinition> removed) : IFieldRepository
{
    private readonly IFieldRepository _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IReadOnlyDictionary<EntityKey, RemovedDefinition> _removed = removed ?? throw new ArgumentNullException(nameof(removed));

    public FieldDefinitionModel GetField(EntityKey key) => _removed.TryGetValue(key, out var gone) ? throw new RemovedDefinitionException(gone) : _inner.GetField(key);
}
