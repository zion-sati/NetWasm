// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>What the types of an edit and those of the program convert to because of it.</summary>
/// <param name="Types">The added types, each with what it converts to.</param>
/// <param name="Converted">The added types that types the program has convert to, by the number of each of those.</param>
internal sealed record AddedTypeRelations(ImmutableArray<AddedType> Types, IReadOnlyDictionary<int, ImmutableArray<int>> Converted)
{
    // Those of Converted that the type is listed with, which only an array gets: it has an interface for its element once the program does.
    public IReadOnlyDictionary<int, ImmutableArray<int>> Listed { get; init; } = ImmutableDictionary<int, ImmutableArray<int>>.Empty;
}
