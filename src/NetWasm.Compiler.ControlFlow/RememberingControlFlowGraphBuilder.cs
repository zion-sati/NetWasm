// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// Most rules leave most bodies as they are, so the next rule asks for the graph of the same body.
internal sealed class RememberingControlFlowGraphBuilder(
    IControlFlowGraphBuilder graphs,
    IRecentResults<CilMethodBody, ControlFlowGraph> recent) : IControlFlowGraphBuilder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IRecentResults<CilMethodBody, ControlFlowGraph> _recent = recent ?? throw new ArgumentNullException(nameof(recent));

    public ControlFlowGraph Build(CilMethodBody methodBody) => _recent.Get(methodBody, _graphs.Build);
}
