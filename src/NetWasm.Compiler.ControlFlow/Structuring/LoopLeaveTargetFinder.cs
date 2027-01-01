// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// By a leave in the protected block or in one of its catches.
internal sealed class LoopLeaveTargetFinder(
    ICatchContinuationFinder continuations,
    IEnteredProtectedBlockFinder protectedBlocks) : ILoopLeaveTargetFinder
{
    private readonly ICatchContinuationFinder _continuations = continuations ?? throw new ArgumentNullException(nameof(continuations));
    private readonly IEnteredProtectedBlockFinder _protectedBlocks =
        protectedBlocks ?? throw new ArgumentNullException(nameof(protectedBlocks));

    public ImmutableHashSet<int> Find(ControlFlowGraph graph, ImmutableHashSet<int> loop)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(loop);
        return _protectedBlocks.Find(graph, loop)
            .SelectMany(region => _continuations.Find(graph, region).Concat(graph.RegionBlocks
                .BlocksFrom(region.TryOffset, region.TryLength)
                .Where(block => graph.ReachableBlocks.Contains(block) &&
                    graph.GetBlock(block).Terminator.Operation == CilOperation.Leave)
                .SelectMany(block => graph.Successors[block])))
            .Where(target => !loop.Contains(target))
            .ToImmutableHashSet();
    }
}
