// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

internal sealed class EvaluatedMethodLedger : IEvaluatedMethodLedger
{
    private readonly ConcurrentDictionary<EntityKey, bool> _methods = new();

    public ImmutableHashSet<EntityKey> Methods => [.. _methods.Keys];

    public void Add(EntityKey method) => _methods.TryAdd(method, true);
}
