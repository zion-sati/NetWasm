// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// An arm runs once a value that takes the branch to it has arrived; a block without a followed branch goes to all after it.
internal sealed class FeasibleArmFollower(IBranchFollower everyArm, ValueFlowGraph graph, RunningCode code) : IBranchFollower
{
    private readonly IBranchFollower _everyArm = everyArm ?? throw new ArgumentNullException(nameof(everyArm));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Follow(ValueFlowMethod method, int block)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Summary.Blocks[block].Branch is not { } branch)
        {
            _everyArm.Follow(method, block);
            return;
        }
        foreach (var arm in branch.Arms) _graph.When(new(branch.Tested, arm.Accepted), () => _code.Start(method, arm.Successor));
    }
}
