// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

internal sealed class BranchPlanner(
    IBranchJoinSelector branchJoins,
    IReachedDispatcherFinder reachedDispatchers,
    IDispatcherExitSelector dispatcherExits,
    ICommonReachableBlockFinder joins,
    IBranchReachabilityOverlapClassifier branchOverlaps) : IBranchPlanner
{
    private readonly IBranchJoinSelector _branchJoins = branchJoins ??
        throw new ArgumentNullException(nameof(branchJoins));
    private readonly IReachedDispatcherFinder _reachedDispatchers = reachedDispatchers ??
        throw new ArgumentNullException(nameof(reachedDispatchers));
    private readonly IDispatcherExitSelector _dispatcherExits = dispatcherExits ??
        throw new ArgumentNullException(nameof(dispatcherExits));
    private readonly ICommonReachableBlockFinder _joins = joins ??
        throw new ArgumentNullException(nameof(joins));
    private readonly IBranchReachabilityOverlapClassifier _branchOverlaps = branchOverlaps ??
        throw new ArgumentNullException(nameof(branchOverlaps));

    public PlannedBranch Plan(ControlFlowStructuringState state, ConditionalArms arms, int? stop, ImmutableHashSet<int> allowed)
    {
        var selection = _branchJoins.Select(new(
            state,
            arms.WhenTrue,
            arms.WhenFalse,
            stop,
            allowed,
            state.LoopContinueTargets.TryPeek(out var continueTarget) ? continueTarget : null,
            state.LoopExitTargets.TryPeek(out var breakTarget) ? breakTarget : null));
        var join = selection.Join;
        var analysisBlocks = selection.AnalysisBlocks;
        var dispatcher = _reachedDispatchers.Find(state, arms, join, analysisBlocks);
        if (dispatcher is not null)
        {
            // The arms rejoin after the dispatcher instead, where its exits do.
            var exits = _dispatcherExits.Select(dispatcher.SelectMany(node => state.Graph.Successors[node]), analysisBlocks);
            join = _joins.Find(state, exits, stop, analysisBlocks);
        }
        // Arms that only duplicate a prefix are proven to split, unless the join moved.
        var provenSplit = !selection.DuplicatedPrefixBlocks.IsEmpty && dispatcher is null;
        var overlaps = !provenSplit &&
            _branchOverlaps.Classify(state, arms.WhenTrue, arms.WhenFalse, join, analysisBlocks);
        return new(arms, join, analysisBlocks, overlaps);
    }
}
