// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The rounds run again after each depth, since the inlined bodies expose calls, constants and accessors of their own.
internal sealed class PassedObjectInliner(
    IFusionPlanner planner,
    IPlannedCallWriter calls,
    IManagedMethodInliner inliner,
    IInliningRounds rounds,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IPassedObjectInliner
{
    private readonly IFusionPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IPlannedCallWriter _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IManagedMethodInliner _inliner = inliner ?? throw new ArgumentNullException(nameof(inliner));
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        var broughtIn = 0;
        for (var depth = 0; ; depth++)
        {
            var plan = depth < maximumDepth ? _planner.Plan(method, body, maximumInstructions) : null;
            if (plan is null || plan.Calls.IsEmpty) return new(body, broughtIn, depth);
            broughtIn = Math.Max(broughtIn, plan.Instructions);
            var direct = _calls.Write(body, plan.Calls);
            var inlined = _inliner.Inline(method, direct, Validated(method, direct).ControlFlow.InstructionEntryStacks,
                planned: plan.Calls.Select(call => direct.Instructions[call.Call].Offset).ToImmutableHashSet());
            if (ReferenceEquals(inlined, direct)) return new(null, broughtIn, depth + 1);
            body = _rounds.Inline(Validated(method, inlined));
        }
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
