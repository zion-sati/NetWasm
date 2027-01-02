// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IExitJoinCandidateRanker
{
    // The blocks outside the loop that every exit reaches, the nearest first, each found when it is asked for.
    IEnumerable<int> Rank(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed);
}
