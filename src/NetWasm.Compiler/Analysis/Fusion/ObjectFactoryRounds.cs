// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The fusions, then those of objects that a called method makes, as an operator called on its source: its body is in the
// caller only while the objects are tried, and stays there only if each of them went. Each group of calls is tried once,
// from the last one back: what a fusion changes comes after the calls still to be tried, so they keep their places. The
// calls a fusion brought are tried next: a second condition on a query is joined to the first in a call of the operator's own.
internal sealed class ObjectFactoryRounds(
    IInliningRounds fusions,
    IObjectFactoryCallFinder factories,
    IReceiverCheckWriter receivers,
    IManagedMethodInliner inliner,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IFactoryGainDecider gains,
    IFusionAttempts attempts) : IInliningRounds
{
    private readonly IInliningRounds _fusions = fusions ?? throw new ArgumentNullException(nameof(fusions));
    private readonly IObjectFactoryCallFinder _factories = factories ?? throw new ArgumentNullException(nameof(factories));
    private readonly IReceiverCheckWriter _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IManagedMethodInliner _inliner = inliner ?? throw new ArgumentNullException(nameof(inliner));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IFactoryGainDecider _gains = gains ?? throw new ArgumentNullException(nameof(gains));
    private readonly IFusionAttempts _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));

    // Each try goes through the whole method, so their number is what keeps a long method's time in line with its size.
    internal const int MaximumTries = 16;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _fusions.Inline(method);
        var groups = _factories.Find(body);
        var left = groups.Length;
        for (var tried = 0; tried < MaximumTries && left > 0; tried++)
        {
            left--;
            if (left >= groups.Length || Fused(method.Method, body, groups[left]) is not { } fused) continue;
            var others = groups.Length - 1;
            body = fused;
            groups = _factories.Find(body);
            left += Math.Max(0, groups.Length - others);
        }

        return body;
    }

    private CilMethodBody? Fused(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
    {
        var (direct, moved) = _receivers.Write(body, calls);
        var inlined = _inliner.Inline(method, direct, Validated(method, direct).ControlFlow.InstructionEntryStacks, planned: moved);
        return ReferenceEquals(inlined, direct)
            ? null
            : _attempts.Attempt(method, inlined).FirstOrDefault(fused => _gains.Gains(body, inlined, fused));
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
