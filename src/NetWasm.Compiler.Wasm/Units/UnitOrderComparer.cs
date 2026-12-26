// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Two orders are equal when they hold equal numbers in the same places.</summary>
internal sealed class UnitOrderComparer : IEqualityComparer<ImmutableArray<ProgramNumber>>
{
    public static UnitOrderComparer Instance { get; } = new();

    public bool Equals(ImmutableArray<ProgramNumber> x, ImmutableArray<ProgramNumber> y) => x.AsSpan().SequenceEqual(y.AsSpan());

    public int GetHashCode(ImmutableArray<ProgramNumber> obj)
    {
        var hash = new HashCode();
        foreach (var number in obj) hash.Add(number.Value);
        return hash.ToHashCode();
    }
}
