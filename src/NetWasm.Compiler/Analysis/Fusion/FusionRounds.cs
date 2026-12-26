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

// The inlining rounds, then fusions: each inlines the calls its new objects are passed to, however large the callees and
// however deep the calls those bring, and replaces the objects by their fields. The rounds run again after each step, since
// the inlined bodies expose calls, constants and accessors of their own. A fusion that
// gains nothing is dropped whole: it would only have grown the code.
internal sealed class FusionRounds(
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
    IMethodSpecializer leftovers) : IInliningRounds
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
    private readonly IMethodSpecializer _leftovers = leftovers ?? throw new ArgumentNullException(nameof(leftovers));

    // An object replaced can leave another one replaceable, as an operator's source in a chain of them.
    internal const int MaximumFusions = 8;

    // How deep the calls an object is passed to may nest.
    internal const int MaximumDepth = 8;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        for (var fusion = 0; fusion < MaximumFusions; fusion++)
        {
            if (Fused(method.Method, body) is not { } fused) break;
            body = fused;
        }
        return body;
    }

    private CilMethodBody? Fused(MethodInstanceModel method, CilMethodBody body)
    {
        // The common case costs one look at the instructions.
        if (!body.Instructions.Any(instruction => _constructions.Read(instruction) is not null)) return null;
        var exposed = _exposing.Inline(Validated(method, body));
        var planned = _planner.Plan(method, exposed);
        if (planned.IsEmpty && ReferenceEquals(exposed, body)) return null;

        // What the rules show can be enough by itself, as when the last call an object was passed to is inlined by them.
        var before = planned.IsEmpty ? body : exposed;
        var fused = exposed;
        for (var depth = 0; depth < MaximumDepth && !planned.IsEmpty; depth++)
        {
            var direct = _calls.Write(fused, planned);
            var inlined = _inliner.Inline(method, direct, Validated(method, direct).ControlFlow.InstructionEntryStacks,
                planned: planned.Select(call => direct.Instructions[call.Call].Offset).ToImmutableHashSet());
            if (ReferenceEquals(inlined, direct)) return null;
            fused = _exposing.Inline(Validated(method, _rounds.Inline(Validated(method, inlined))));
            planned = _planner.Plan(method, fused);
        }
        var replaced = _objects.Rewrite(fused);
        if (!_gains.Gains(_objects.Rewrite(before), replaced)) return null;

        // A struct the object held, as the enumerator of its source, is a local only now, and its methods inline like any
        // other local's. So is a reference it held: what the method knows of the source, the object's calls on it know.
        // What its last calls stored in it, as Dispose does, nothing reads any more.
        return _leftovers.Rewrite(_exposing.Inline(Validated(method, _rounds.Inline(Validated(method, replaced)))));
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
