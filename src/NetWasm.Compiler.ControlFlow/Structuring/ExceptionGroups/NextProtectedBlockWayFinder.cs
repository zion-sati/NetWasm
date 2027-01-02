// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The next protected block is laid out in the sequence the group is in, never in the code of a continuation.
internal sealed class NextProtectedBlockWayFinder : INextProtectedBlockWayFinder
{
    public IReadOnlyList<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, int start, int boundary,
        ImmutableHashSet<int> stops)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(stops);
        return [.. entries.Where(entry => IsNext(entry) || BlocksStarting.ReachedBetween(graph, [entry], start, boundary, stops)
            .Any(block => graph.Successors[block].Any(IsNext)))];

        bool IsNext(int block) =>
            graph.GetBlock(block).StartOffset == boundary && graph.RegionBlocks.TryRegionsStartingAt(block).Count != 0;
    }
}
