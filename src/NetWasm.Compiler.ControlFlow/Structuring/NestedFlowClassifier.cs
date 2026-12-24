// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Each edge once. A group's parts are runs of its protected code that its nested groups' tries start, so two offsets
// lie in different parts of a group only when one of its nested groups starts between them. An edge can therefore
// cross parts only in the innermost group whose try holds both its ends: in every group around that one, both ends lie
// in the one nested group that leads to it. Reading every block of every group's try instead cost each group the
// blocks of all the groups inside it, the square of the nesting depth.
internal sealed class NestedFlowClassifier(
    IProtectedPartStartReader parts,
    ITryTreeBuilder trees,
    IPartTransferClassifier transfers) : INestedFlowClassifier
{
    private readonly IProtectedPartStartReader _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly ITryTreeBuilder _trees = trees ?? throw new ArgumentNullException(nameof(trees));
    private readonly IPartTransferClassifier _transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));

    public IReadOnlySet<ExceptionGroupSource> Classify(
        ControlFlowStructuringState state,
        IReadOnlyList<NestedFlowGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(groups);
        var found = new HashSet<ExceptionGroupSource>();
        if (groups.Count == 0)
        {
            return found;
        }
        int[][] partStarts = [.. groups.Select(_parts.Read)];
        var tries = _trees.Build(groups, state.Graph);
        foreach (var block in state.Graph.Blocks)
        {
            var from = block.StartOffset;
            foreach (var successor in state.Graph.Successors[block.Index])
            {
                var to = state.Graph.GetBlock(successor).StartOffset;
                var holder = tries.InnermostHolding(block.Index, to);
                if (holder < 0 || partStarts[holder].Length == 1 || found.Contains(groups[holder].Source))
                {
                    continue;
                }
                if (_transfers.Crosses(partStarts[holder], from, to))
                {
                    found.Add(groups[holder].Source);
                }
            }
        }
        return found;
    }
}
