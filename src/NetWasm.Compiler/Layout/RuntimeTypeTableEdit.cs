// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Layout;

/// <summary>What an edit does to the entries of a running program's type table.</summary>
/// <param name="Added">The entries of the types the program does not have yet.</param>
/// <param name="Converted">The added types that types the program has convert to, by the number of each of those.</param>
/// <param name="Removed">The types that are to have the mark of a removed type, and no other is.</param>
internal sealed record RuntimeTypeTableEdit(
    ImmutableArray<RuntimeTypeTableEntry> Added,
    IReadOnlyDictionary<int, ImmutableArray<int>> Converted,
    IReadOnlySet<int> Removed)
{
    // The interfaces among those that an array of the program is listed with.
    public IReadOnlyDictionary<int, ImmutableArray<int>> Listed { get; init; } = ImmutableDictionary<int, ImmutableArray<int>>.Empty;
}
