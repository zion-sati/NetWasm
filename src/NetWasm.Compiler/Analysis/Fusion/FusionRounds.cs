// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The inlining rounds, then fusions. What a fusion leaves of the bodies it brings in shows only once it is done, so a
// step may bring in more than the budget while that works out. Once it did not, the rest keep to the budget: each step
// goes through the whole method.
internal sealed class FusionRounds(IInliningRounds rounds, IFusionStep step, int budget, int trialBudget) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IFusionStep _step = step ?? throw new ArgumentNullException(nameof(step));

    // An object replaced can leave another one replaceable, as an operator's source in a chain of them.
    internal const int MaximumFusions = 8;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        var allowed = trialBudget;
        for (var fusion = 0; fusion < MaximumFusions; fusion++)
        {
            var attempt = _step.Fuse(method.Method, body, allowed);
            if (attempt.Fused is null && attempt.BroughtIn > budget)
            {
                allowed = budget;
                attempt = _step.Fuse(method.Method, body, allowed);
            }
            if (attempt.Fused is not { } fused) break;
            body = fused;
        }
        return body;
    }
}
