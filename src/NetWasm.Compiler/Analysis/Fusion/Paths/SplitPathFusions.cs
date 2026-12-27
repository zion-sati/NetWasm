// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The body fused as it is, then with its paths split. A split has grown the body already, so its fusions are rounds of their
// own, which may be held to less.
internal sealed class SplitPathFusions(
    IInliningRounds fusions,
    IFusionAttempts splits,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IFusionAttempts
{
    private readonly IInliningRounds _fusions = fusions ?? throw new ArgumentNullException(nameof(fusions));
    private readonly IFusionAttempts _splits = splits ?? throw new ArgumentNullException(nameof(splits));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        return Attempts(method, body);
    }

    private IEnumerable<CilMethodBody> Attempts(MethodInstanceModel method, CilMethodBody body)
    {
        var fused = _fusions.Inline(new(method, _stacks.Validate(_graphs.Build(body))));
        yield return fused;
        foreach (var split in _splits.Attempt(method, fused)) yield return split;
    }
}
