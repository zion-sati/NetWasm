// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IFusionAttemptsFactory
{
    // The attempts at a body with several queries, which share as many times the instructions one alone may take, given the
    // lines whose objects are each query's. Together they go through no more than about so many instructions.
    IQueryAttempts Create(ImmutableArray<ImmutableHashSet<int>> owners, long maximumWalk);
}
