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
//
// Calls that only pass on what another call makes come after the others, with the tries those leave. The calls they pass on
// are in the caller as well before the objects are tried, and each of them is a try too.
internal sealed class ObjectFactoryRounds(
    IInliningRounds fusions,
    IObjectFactoryCallFinder factories,
    IObjectFactoryCallFinder passedOn,
    IObjectFactoryCallFinder all,
    IReceiverCheckWriter receivers,
    IManagedMethodInliner inliner,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IFactoryGainDecider gains,
    IFusionAttempts attempts) : IInliningRounds
{
    private readonly IInliningRounds _fusions = fusions ?? throw new ArgumentNullException(nameof(fusions));
    private readonly IObjectFactoryCallFinder _factories = factories ?? throw new ArgumentNullException(nameof(factories));
    private readonly IObjectFactoryCallFinder _passedOn = passedOn ?? throw new ArgumentNullException(nameof(passedOn));
    private readonly IObjectFactoryCallFinder _all = all ?? throw new ArgumentNullException(nameof(all));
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
        var tries = MaximumTries;
        var body = Tried(method.Method, _fusions.Inline(method), _factories, Opened, ref tries);
        return Tried(method.Method, body, _passedOn, OpenedThrough, ref tries);
    }

    // The body with a group's callees in it, or null where they stay calls.
    private delegate CilMethodBody? Opening(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls, ref int tries);

    private CilMethodBody Tried(MethodInstanceModel method, CilMethodBody body, IObjectFactoryCallFinder factories, Opening open, ref int tries)
    {
        if (tries == 0) return body;
        var groups = factories.Find(body);
        for (var left = groups.Length; tries > 0 && left > 0;)
        {
            tries--;
            left--;
            if (left >= groups.Length || open(method, body, groups[left], ref tries) is not { } opened ||
                _attempts.Attempt(method, opened).FirstOrDefault(fused => _gains.Gains(body, opened, fused)) is not { } fused) continue;
            var others = groups.Length - 1;
            body = fused;
            groups = factories.Find(body);
            left += Math.Max(0, groups.Length - others);
        }

        return body;
    }

    private CilMethodBody? Opened(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls, ref int tries)
    {
        var (direct, moved) = _receivers.Write(body, calls);
        var inlined = _inliner.Inline(method, direct, Validated(method, direct).ControlFlow.InstructionEntryStacks, planned: moved);
        return ReferenceEquals(inlined, direct) ? null : inlined;
    }

    private CilMethodBody? OpenedThrough(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls, ref int tries)
    {
        var groups = _all.Find(body);
        var place = groups.IndexOf(groups.First(calls.SetEquals));
        var opened = Opened(method, body, calls, ref tries);
        while (opened is not null && tries > 0 && _all.Find(opened) is var found && found.Length >= groups.Length)
        {
            tries--;
            if (Opened(method, opened, found[place], ref tries) is not { } deeper) break;
            opened = deeper;
        }

        return opened;
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
