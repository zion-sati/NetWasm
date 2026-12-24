// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

internal sealed class BranchDispatcherPlanner(
    IReachableBlockFinder reachableBlocks,
    ICommonReachableBlockFinder joins) : IBranchDispatcherPlanner
{
    private readonly IReachableBlockFinder _reachableBlocks = reachableBlocks ??
        throw new ArgumentNullException(nameof(reachableBlocks));
    private readonly ICommonReachableBlockFinder _joins = joins ??
        throw new ArgumentNullException(nameof(joins));

    public BranchDispatcher Plan(ControlFlowStructuringState state, int block, PlannedBranch branch)
    {
        // The branch can also be a loop-continue target. It must seed the dispatcher even though join analysis excludes
        // terminal transfers.
        var component = _reachableBlocks.Find(state, block, branch.Join, branch.AnalysisBlocks.Add(block));
        var exits = component
            .SelectMany(node => state.Graph.Successors[node])
            .Where(successor => !component.Contains(successor))
            .Where(branch.AnalysisBlocks.Contains)
            .Distinct()
            .Order()
            .ToArray();
        return new(component, _joins.Find(state, exits, branch.Join, branch.AnalysisBlocks));
    }
}
