// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Code that ends before the method does goes on at the block there. Code that runs past every such place still meets
// somewhere, though a target may go back into the protected block (the next step of the loop the block is in) or end the
// method; from there on it belongs to what follows the group, and in the dispatcher it would be laid out a second time.
// Of the blocks where every target's code arrives or ends the method, the nearest that the dispatcher can end before.
internal sealed class ContinuationJoinFinder(
    IExitJoinCandidateRanker candidates,
    IExitJoinPathVerifier paths,
    IContinuationJoinVerifier joins) : IContinuationJoinFinder
{
    private readonly IExitJoinCandidateRanker _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IExitJoinPathVerifier _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IContinuationJoinVerifier _joins = joins ?? throw new ArgumentNullException(nameof(joins));

    public int? Find(ControlFlowGraph graph, PendingContinuationDispatcher pending)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(pending);
        if (pending.End < graph.MethodBody.Instructions[^1].NextOffset) return graph.GetBlockAtOffset(pending.End).Index;
        int[] entries = [.. pending.Targets.Select(target => graph.GetBlockAtOffset(target).Index).Distinct()];
        return _candidates.Rank(graph, entries, [], graph.ReachableBlocks)
            .Where(join => entries.All(entry => _paths.Verify(graph, entry, join, [], graph.ReachableBlocks)) &&
                _joins.Verify(graph, pending, join))
            .Select(join => (int?)join)
            .FirstOrDefault();
    }
}
