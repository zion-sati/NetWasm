// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The state for a layout with one dispatcher per control-flow domain (the method's own code, and each handler's or
// filter's), holding all of its blocks, and no loops. Every continuation of a protected block is then a block of the
// dispatcher around it, so each leave goes on through that dispatcher, wherever the leaves of a protected block meet.
internal sealed class ScopeDispatcherStateBuilder(
    IExceptionContinuationGraphProjector exceptionContinuations,
    IControlFlowDomainFinder domains) : IControlFlowStructuringStateBuilder
{
    private readonly IExceptionContinuationGraphProjector _exceptionContinuations = exceptionContinuations ??
        throw new ArgumentNullException(nameof(exceptionContinuations));
    private readonly IControlFlowDomainFinder _domains = domains ?? throw new ArgumentNullException(nameof(domains));

    public ControlFlowStructuringState Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var continuations = _exceptionContinuations.Project(validated.Graph);
        var state = new ControlFlowStructuringState(validated)
        {
            ContinuationGraph = continuations,
            DispatchesScopes = true,
        };
        foreach (var domain in _domains.Find(continuations))
        {
            foreach (var block in domain.Blocks)
            {
                state.DispatchersByNode.TryAdd(block, domain.Blocks);
            }
        }
        return state;
    }
}
