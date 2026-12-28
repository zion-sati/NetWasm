// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Moves the code for which a handler does nothing out before its protected block, whose loop can then be copied whole.
internal sealed class IdleStartRewriter(IControlFlowGraphBuilder graphs, IIdleStartPlanner starts, IRegionSplitWriter writer) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IIdleStartPlanner _starts = starts ?? throw new ArgumentNullException(nameof(starts));
    private readonly IRegionSplitWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.IsEmpty) return body;
        // The local is stored before what is left of the block, so each is taken apart once.
        while (_starts.Plan(_graphs.Build(body)) is { } split) body = _writer.Write(split);
        return body;
    }
}
