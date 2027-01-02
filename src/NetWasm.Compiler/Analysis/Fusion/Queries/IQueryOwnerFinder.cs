// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IQueryOwnerFinder
{
    // For each query the lines whose objects are its own.
    ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body, ImmutableArray<QueryCalls> queries);
}
