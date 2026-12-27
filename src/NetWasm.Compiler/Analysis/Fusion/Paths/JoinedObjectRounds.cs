// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The rounds, then the paths split of the objects that still meet another value: a call that made one may have been inlined
// before anything was fused, and a fusion kept for the objects it removed may have brought another. A method where none does
// costs one look at its joins.
internal sealed class JoinedObjectRounds(
    IInliningRounds rounds,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IJoinedAllocationFinder joins,
    IFusionAttempts splits,
    IFusionGainDecider gains) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IJoinedAllocationFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IFusionAttempts _splits = splits ?? throw new ArgumentNullException(nameof(splits));
    private readonly IFusionGainDecider _gains = gains ?? throw new ArgumentNullException(nameof(gains));

    // Each goes through the whole method, so their number is what keeps a long method's time in line with its size.
    internal const int MaximumSplits = 4;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        for (var splits = 0; splits < MaximumSplits; splits++)
        {
            if (_joins.Find(_stacks.Validate(_graphs.Build(body))).IsEmpty) break;
            if (_splits.Attempt(method.Method, body).FirstOrDefault(split => _gains.Gains(body, split)) is not { } fused) break;
            body = fused;
        }
        return body;
    }
}
