// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Inlines the calls the body's new objects are passed to, however deep the calls those bring, and replaces the objects by
// their fields. The rounds run again after each step, since the inlined bodies expose calls, constants and accessors of
// their own. A fusion that gains nothing, or grows the body too much, is dropped whole.
internal sealed class FusionStep(
    IInliningRounds rounds,
    IInliningRounds exposing,
    IReplaceableConstructionReader constructions,
    IFusionPlanner planner,
    IPlannedCallWriter calls,
    IManagedMethodInliner inliner,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    INonEscapingAllocationReplacer objects,
    IFusionGainDecider gains,
    IFusedBodyFinisher finisher) : IFusionStep
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IInliningRounds _exposing = exposing ?? throw new ArgumentNullException(nameof(exposing));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly IFusionPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IPlannedCallWriter _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IManagedMethodInliner _inliner = inliner ?? throw new ArgumentNullException(nameof(inliner));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly INonEscapingAllocationReplacer _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IFusionGainDecider _gains = gains ?? throw new ArgumentNullException(nameof(gains));
    private readonly IFusedBodyFinisher _finisher = finisher ?? throw new ArgumentNullException(nameof(finisher));

    // How deep the calls an object is passed to may nest.
    internal const int MaximumDepth = 8;

    public FusionAttempt Fuse(MethodInstanceModel method, CilMethodBody body, int maximumInstructions)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);

        // The common case costs one look at the instructions.
        if (!body.Instructions.Any(instruction => _constructions.Read(instruction) is not null)) return default;
        var exposed = _exposing.Inline(Validated(method, body));
        var plan = _planner.Plan(method, exposed, maximumInstructions);
        if (plan.Calls.IsEmpty && ReferenceEquals(exposed, body)) return default;

        // What the rules show can be enough by itself, as when the last call an object was passed to is inlined by them.
        var before = plan.Calls.IsEmpty ? body : exposed;
        var fused = exposed;
        var broughtIn = 0;
        for (var depth = 0; depth < MaximumDepth && !plan.Calls.IsEmpty; depth++)
        {
            broughtIn = Math.Max(broughtIn, plan.Instructions);
            var direct = _calls.Write(fused, plan.Calls);
            var inlined = _inliner.Inline(method, direct, Validated(method, direct).ControlFlow.InstructionEntryStacks,
                planned: plan.Calls.Select(call => direct.Instructions[call.Call].Offset).ToImmutableHashSet());
            if (ReferenceEquals(inlined, direct)) return new(null, broughtIn);
            fused = _exposing.Inline(Validated(method, _rounds.Inline(Validated(method, inlined))));
            plan = _planner.Plan(method, fused, maximumInstructions);
        }
        var replaced = _objects.Rewrite(fused);
        var unfused = _objects.Rewrite(before);
        if (!_gains.Gains(unfused, replaced)) return new(null, broughtIn);

        // A struct the object held, as the enumerator of its source, is a local only now, and its methods inline like any
        // other local's. So is a reference it held: what the method knows of the source, the object's calls on it know.
        // What its last calls stored in it, as Dispose does, nothing reads any more.
        return new(_finisher.Finish(_exposing.Inline(Validated(method, _rounds.Inline(Validated(method, replaced)))), broughtIn, unfused), broughtIn);
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
