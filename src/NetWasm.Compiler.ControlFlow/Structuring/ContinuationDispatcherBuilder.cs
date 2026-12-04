// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class ContinuationDispatcherBuilder(IReachableBlockFinder reachableBlocks) : IContinuationDispatcherBuilder
{
    private readonly IReachableBlockFinder _reachableBlocks = reachableBlocks ?? throw new ArgumentNullException(nameof(reachableBlocks));

    public StructuredDispatcherDraft Build(
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        IEnumerable<int> targets,
        int end)
    {
        ArgumentNullException.ThrowIfNull(structuredControlFlow);
        var targetArray = targets.Distinct().Order().ToArray();
        var allowed = BlocksStarting.Between(state.Graph, targetArray[0], end);
        var component = targetArray
            .Select(target => state.Graph.GetBlockAtOffset(target).Index)
            .SelectMany(target => _reachableBlocks.Find(state.Graph, target, allowed))
            .ToImmutableHashSet();
        // Built once for its group, where the group is first placed, and placed as it is wherever else: it takes
        // nothing from the code around that place. Its blocks are emitted apart from that code, so they start their own
        // label scope, and falling out of its exits goes to its join, not where the code around it falls out to.
        var enclosingScope = state.BeginLabelScope();
        var enclosingFallsOutTo = state.FallsOutTo;
        state.FallsOutTo = null;
        StructuredDispatcherDraft dispatcher;
        try
        {
            dispatcher = structuredControlFlow.Build(
                state,
                null,
                component,
                allowed,
                null,
                []);
        }
        finally
        {
            state.FallsOutTo = enclosingFallsOutTo;
            state.EndLabelScope(enclosingScope);
        }
        return dispatcher with
        {
            Blocks = [.. dispatcher.Blocks.Select(block => block with
            {
                IsOriginal = MarkContinuationOwnership(block),
            })],
        };

        bool MarkContinuationOwnership(StructuredDispatcherBlockDraft block)
        {
            state.ContinuationOwnedBlocks.Add(block.Block.Index);
            return block.IsOriginal;
        }
    }
}
