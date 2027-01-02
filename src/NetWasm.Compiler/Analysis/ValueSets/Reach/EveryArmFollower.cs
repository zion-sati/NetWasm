// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// Every branch goes both ways: the same analysis without what it is for, to compare with.
internal sealed class EveryArmFollower(RunningCode code) : IBranchFollower
{
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Follow(ValueFlowMethod method, int block)
    {
        ArgumentNullException.ThrowIfNull(method);
        foreach (var next in method.Body.ControlFlow.Graph.Successors[block]) _code.Start(method, next);
    }
}
