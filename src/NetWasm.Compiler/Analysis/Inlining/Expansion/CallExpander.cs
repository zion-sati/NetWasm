// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class CallExpander(
    IArgumentWriteDecider argumentWrites,
    IConstructedInstancePlacer instances,
    IValueReceiverReader receivers,
    IForwardedArgumentFinder forwarding,
    ITerminalContinuationInliningPlanner terminalContinuations,
    ICalleeWriter callees,
    ICalleeWriter continuedCallees,
    IProtectedCallSiteReader protectedSites,
    ICalleeWriter protectedCallees) : ICallExpander
{
    private readonly IArgumentWriteDecider _argumentWrites = argumentWrites ?? throw new ArgumentNullException(nameof(argumentWrites));
    private readonly IConstructedInstancePlacer _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly IValueReceiverReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IForwardedArgumentFinder _forwarding = forwarding ?? throw new ArgumentNullException(nameof(forwarding));
    private readonly ITerminalContinuationInliningPlanner _terminalContinuations =
        terminalContinuations ?? throw new ArgumentNullException(nameof(terminalContinuations));
    private readonly ICalleeWriter _callees = callees ?? throw new ArgumentNullException(nameof(callees));
    private readonly ICalleeWriter _continuedCallees = continuedCallees ?? throw new ArgumentNullException(nameof(continuedCallees));
    private readonly IProtectedCallSiteReader _protectedSites = protectedSites ?? throw new ArgumentNullException(nameof(protectedSites));
    private readonly ICalleeWriter _protectedCallees = protectedCallees ?? throw new ArgumentNullException(nameof(protectedCallees));

    public CallExpansion? Expand(InliningCaller caller, int call, ManagedInliningPlan plan, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(output);
        var body = caller.Body;
        var instruction = body.Instructions[call];
        // Read first: a call that stays leaves nothing written.
        var site = plan.Body.ExceptionRegions.IsEmpty ? null : _protectedSites.Read(caller, call, plan);
        if (site is null && !plan.Body.ExceptionRegions.IsEmpty) return null;
        CilInstruction? receiver = null;
        ConstructedInstance? instance = null;
        if (instruction.Operation == CilOperation.NewObject)
        {
            if (_argumentWrites.IsWritten(plan.Body, 0)) return null;
            instance = _instances.Place(caller.Producers, call, plan.Method.DeclaringType, output);
        }
        else if (!plan.Method.Definition.IsStatic && plan.Method.DeclaringType.IsValueType)
        {
            if (_receivers.Read(caller, call, plan) is not { } passed) return null;
            receiver = passed.Address;
            if (receiver is not null) output.Drop(receiver);
        }

        // A load whose value waited in a local while an earlier callee ran stays, as that callee's body takes the value.
        var found = _forwarding.Find(caller, call, plan, receiver is not null || instance is not null, instance?.Local);
        var forwarded = found.RemoveRange(found.Where(load => output.Holds(load.Value)).Select(static load => load.Key));
        foreach (var load in forwarded.Values)
        {
            output.Drop(load);
        }

        var inlined = new InlinedCall(instruction, plan)
        {
            Receiver = receiver,
            Forwarded = forwarded,
            Instance = instance,
            Site = site,
            TryFollows = body.ExceptionRegions.Any(region => region.TryOffset == instruction.NextOffset),
        };
        // The body reaches a constructed value by address.
        if (instance is { Local: var local })
        {
            inlined = inlined with { Receiver = inlined.Synthesize(CilOperation.LoadLocalAddress, new CilOperand.Index(local)) };
        }
        // A continuation would move caller instructions across exception region boundaries, and would not push a
        // constructed value.
        else if (site is null && body.ExceptionRegions.IsEmpty)
        {
            inlined = inlined with
            {
                Continuation = _terminalContinuations.Plan(new(body, call, plan, caller.Producers.Stacks)),
            };
        }
        var writer = site is not null ? _protectedCallees : inlined.Continuation is null ? _callees : _continuedCallees;
        writer.Write(inlined, output);
        return new(
            inlined.Continuation?.ConsumedThroughIndex ?? call,
            instance?.Store,
            plan.Body.MaxStack + (instance is null ? 0 : 1));
    }
}
