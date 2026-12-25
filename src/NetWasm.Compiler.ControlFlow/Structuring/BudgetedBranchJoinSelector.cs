// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Arms that share blocks can each get a copy of them. The arms of a copied branch may share blocks again, so where paths
// cross time after time, as in two chains of tests that go into each other, the copies double at each crossing. The copies
// of a method therefore add up to its own blocks at most. The branches after that select without copies, and what crosses
// there becomes labeled blocks.
internal sealed class BudgetedBranchJoinSelector(IBranchJoinSelector copying, IBranchJoinSelector copyless) : IBranchJoinSelector
{
    private readonly IBranchJoinSelector _copying = copying ?? throw new ArgumentNullException(nameof(copying));
    private readonly IBranchJoinSelector _copyless = copyless ?? throw new ArgumentNullException(nameof(copyless));

    public BranchJoinSelection Select(BranchJoinSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var state = request.State;
        var selection = _copying.Select(request);
        // A branch inside a copy is selected again for each copy, so this counts every one.
        var copied = state.CopiedBlocks + selection.DuplicatedPrefixBlocks.Count;
        if (copied > state.Graph.ReachableBlocks.Count) return _copyless.Select(request);
        state.CopiedBlocks = copied;
        return selection;
    }
}
