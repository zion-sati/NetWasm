// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// The ranks CoreLib creates multidimensional arrays of by itself.
internal static class ArrayCreationRanks
{
    internal static readonly ImmutableArray<int> Rectangular = [2, 3];

    // With lower bounds, a rank-one array is T[*]; MakeArrayType(rank) makes the same ranks.
    internal static readonly ImmutableArray<int> Bounded = [1, 2, 3];
}
