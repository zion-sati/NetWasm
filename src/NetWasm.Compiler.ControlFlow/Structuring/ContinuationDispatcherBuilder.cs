// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class ContinuationDispatcherBuilder(
    IReachableBlockFinder reachableBlocks,
    IContinuationJoinFinder joins) : IContinuationDispatcherBuilder
{
    private readonly IReachableBlockFinder _reachableBlocks = reachableBlocks ?? throw new ArgumentNullException(nameof(reachableBlocks));
    private readonly IContinuationJoinFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));

    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        PendingContinuationDispatcher pending)
    {
        ArgumentNullException.ThrowIfNull(structuredControlFlow);
        ArgumentNullException.ThrowIfNull(pending);
        return StructureDispatcher(structuredControlFlow, state, pending);
    }

    private IEnumerable<HeapCall<object?>> StructureDispatcher(
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        PendingContinuationDispatcher pending)
    {
        var targetArray = pending.Targets.Distinct().Order().ToArray();
        int[] entries = [.. targetArray.Select(target => state.Graph.GetBlockAtOffset(target).Index)];
        var join = _joins.Find(state.Graph, pending);
        var allowed = BlocksStarting.ReachedBetween(state.Graph, entries, targetArray[0], pending.End,
            join is int met ? [met] : null);
        var component = entries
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
            yield return HeapCall.Call(structuredControlFlow.Structure(
                state,
                null,
                component,
                allowed,
                null,
                []));
            dispatcher = state.Returned<StructuredDispatcherDraft>();
        }
        finally
        {
            state.FallsOutTo = enclosingFallsOutTo;
            state.EndLabelScope(enclosingScope);
        }
        yield return HeapCall.Return<object?>(new ContinuationDispatch(dispatcher with
        {
            Blocks = [.. dispatcher.Blocks.Select(block => block with
            {
                IsOriginal = MarkContinuationOwnership(block),
            })],
        }, join));

        bool MarkContinuationOwnership(StructuredDispatcherBlockDraft block)
        {
            state.ContinuationOwnedBlocks.Add(block.Block.Index);
            return block.IsOriginal;
        }
    }
}
