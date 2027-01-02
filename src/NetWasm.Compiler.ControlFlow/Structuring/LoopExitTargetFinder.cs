// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A loop's blocks leave it by their own edges and through the catches of the protected blocks they enter. Those of a
// protected block that holds the whole loop don't count: where they go on would be where the loop ends, and the loop's own
// second exit, to the code after it in the protected block, would have no place to go.
internal sealed class LoopExitTargetFinder(
    ICatchContinuationFinder continuations,
    IEnteredProtectedBlockFinder protectedBlocks) : ILoopExitTargetFinder
{
    private readonly ICatchContinuationFinder _continuations = continuations ?? throw new ArgumentNullException(nameof(continuations));
    private readonly IEnteredProtectedBlockFinder _protectedBlocks =
        protectedBlocks ?? throw new ArgumentNullException(nameof(protectedBlocks));

    public ImmutableHashSet<int> Find(ControlFlowGraph graph, ImmutableHashSet<int> component) =>
        component.SelectMany(block => graph.Successors[block])
            .Concat(_protectedBlocks.Find(graph, component).SelectMany(region => _continuations.Find(graph, region)))
            .Where(block => !component.Contains(block))
            .ToImmutableHashSet();
}
