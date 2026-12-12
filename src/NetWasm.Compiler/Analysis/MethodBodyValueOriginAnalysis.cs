// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The body's own control flow graph, validated afresh, so the origins describe the body as it is now and not a graph an
// earlier pass built before rewriting it.
internal sealed class MethodBodyValueOriginAnalysis(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins) : IMethodBodyValueOriginAnalysis
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));

    public StackValueOrigins Analyze(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _origins.Analyze(_stacks.Validate(_graphs.Build(body)));
    }
}
