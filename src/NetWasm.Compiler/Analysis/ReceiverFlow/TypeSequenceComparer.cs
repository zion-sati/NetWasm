// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Type lists equal when they hold the same types in the same order.</summary>
internal sealed class TypeSequenceComparer : IEqualityComparer<ImmutableArray<CliTypeIdentity>>
{
    public static TypeSequenceComparer Instance { get; } = new();

    public bool Equals(ImmutableArray<CliTypeIdentity> x, ImmutableArray<CliTypeIdentity> y) =>
        x.AsSpan().SequenceEqual(y.AsSpan());

    public int GetHashCode(ImmutableArray<CliTypeIdentity> types)
    {
        var hash = new HashCode();
        foreach (var type in types) hash.Add(type);
        return hash.ToHashCode();
    }
}
