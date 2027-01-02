// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// One builder for all who ask, so that a rule finds the graph the rule before it built.
internal sealed class RememberingControlFlowGraphBuilderFactory : IControlFlowGraphBuilderFactory
{
    private readonly RememberingControlFlowGraphBuilder _builder;

    public RememberingControlFlowGraphBuilderFactory(IControlFlowGraphBuilderFactory graphs)
    {
        ArgumentNullException.ThrowIfNull(graphs);
        _builder = new(graphs.Create(), new RecentResults<CilMethodBody, ControlFlowGraph>());
    }

    public IControlFlowGraphBuilder Create() => _builder;
}
