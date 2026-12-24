// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// The effects a body has been found to have so far, and the methods whose effects they were read from.
internal sealed class ByRefEffectMarks
{
    private readonly ImmutableHashSet<int>.Builder _written = ImmutableHashSet.CreateBuilder<int>();
    private readonly ImmutableHashSet<int>.Builder _escaped = ImmutableHashSet.CreateBuilder<int>();
    private readonly ImmutableHashSet<int>.Builder _returned = ImmutableHashSet.CreateBuilder<int>();

    public HashSet<string> Callees { get; } = new(StringComparer.Ordinal);

    internal void Write(IEnumerable<int> origins) => _written.UnionWith(origins);

    internal void Escape(IEnumerable<int> origins) => _escaped.UnionWith(origins);

    internal void Return(IEnumerable<int> origins) => _returned.UnionWith(origins);

    // A use that is not proved read-only may write and keep what it is given.
    internal void MarkUnknown(IEnumerable<IEnumerable<int>> origins)
    {
        foreach (var origin in origins)
        {
            _written.UnionWith(origin);
            _escaped.UnionWith(origin);
        }
    }

    internal ManagedByRefMethodEffects ToEffects() => new(_written.ToImmutable(), _escaped.ToImmutable(), _returned.ToImmutable());
}
