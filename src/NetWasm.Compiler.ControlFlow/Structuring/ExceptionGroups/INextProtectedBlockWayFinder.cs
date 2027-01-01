// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal interface INextProtectedBlockWayFinder
{
    // The entries whose code from the start on goes on to the protected block at the boundary, without passing a stop.
    IReadOnlyList<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, int start, int boundary,
        ImmutableHashSet<int> stops);
}
