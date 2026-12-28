// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The inlining rounds, then fusions. What a fusion leaves of the bodies it brings in shows only once it is done, so a
// step may bring in more than the budget while that works out. Once it did not, the rest keep to the budget: each step
// goes through the whole method. Objects none is left to inline for are replaced where something changed the body: a fusion,
// or what the caller did before, as opening a call or splitting a path. In any other body a later pass replaces them.
internal sealed class FusionRounds(
    IInliningRounds rounds,
    IFusionStep step,
    IInliningRounds leftovers,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    int budget,
    int trialBudget,
    bool isChanged) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IFusionStep _step = step ?? throw new ArgumentNullException(nameof(step));
    private readonly IInliningRounds _leftovers = leftovers ?? throw new ArgumentNullException(nameof(leftovers));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    // An object replaced can leave another one replaceable, as an operator's source in a chain of them.
    internal const int MaximumFusions = 8;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        var allowed = trialBudget;
        var changed = isChanged;
        for (var fusion = 0; fusion < MaximumFusions; fusion++)
        {
            var attempt = _step.Fuse(method.Method, body, allowed);
            if (attempt.Fused is null && attempt.BroughtIn > budget)
            {
                allowed = budget;
                attempt = _step.Fuse(method.Method, body, allowed);
            }
            var next = attempt.Fused ?? (changed ? _leftovers.Inline(new(method.Method, _stacks.Validate(_graphs.Build(body)))) : body);
            if (ReferenceEquals(next, body)) break;
            body = next;
            changed = true;
        }
        return body;
    }
}
