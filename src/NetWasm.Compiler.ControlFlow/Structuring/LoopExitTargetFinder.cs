// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A loop's blocks leave it by their own edges and through the catches of the protected blocks they enter. A protected
// block that holds the whole loop and starts with it is not one the loop enters: its catches leave that block, not the
// loop. Counted as an exit, where they go on would be where the loop ends, and the loop's own second exit, to the code
// after it in the protected block, would have no place to go.
internal sealed class LoopExitTargetFinder(ICatchContinuationFinder continuations) : ILoopExitTargetFinder
{
    private readonly ICatchContinuationFinder _continuations = continuations ?? throw new ArgumentNullException(nameof(continuations));

    public ImmutableHashSet<int> Find(ControlFlowGraph graph, ImmutableHashSet<int> component)
    {
        var exits = component.SelectMany(block => graph.Successors[block]);
        var entered = component.SelectMany(graph.RegionBlocks.TryRegionsStartingAt).ToArray();
        if (entered.Length != 0)
        {
            var last = component.Max(block => graph.GetBlock(block).StartOffset);
            exits = exits.Concat(entered
                .Where(region => last >= region.TryOffset + region.TryLength)
                .SelectMany(region => _continuations.Find(graph, region)));
        }
        return exits.Where(block => !component.Contains(block)).ToImmutableHashSet();
    }
}
