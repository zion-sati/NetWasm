// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal sealed class WithheldArmFinder : IWithheldArmFinder
{
    public ImmutableArray<WithheldArm> Find(ValueFlowMethod method, ValueFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(graph);
        var arms = ImmutableArray.CreateBuilder<WithheldArm>();
        var blocks = method.Body.ControlFlow.Graph.Blocks;
        foreach (var block in blocks)
        {
            if (!method.Runs[block.Index] || method.Summary.Blocks[block.Index].Branch is not { } branch) continue;
            foreach (var arm in branch.Arms)
            {
                if (method.Runs[arm.Successor]) continue;
                arms.Add(new(block.Terminator.Offset, blocks[arm.Successor].StartOffset, graph.Values(branch.Tested), arm.Accepted));
            }
        }
        return arms.ToImmutable();
    }
}
