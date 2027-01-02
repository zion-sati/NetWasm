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

// Inlines the calls the body's new objects are passed to and replaces the objects by their fields. One that goes can have
// been all that hid the calls on another, as the iterator of Take hides those on its source's, so what it leaves is finished
// and planned again. A fusion that gains nothing, or grows the body too much, is dropped whole.
internal sealed class FusionStep(
    IInliningRounds exposing,
    IInliningRounds settling,
    IReplaceableConstructionReader constructions,
    IPassedObjectInliner passed,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    INonEscapingAllocationReplacer objects,
    IFusionGainDecider gains,
    IFusedBodyFinisher finisher) : IFusionStep
{
    private readonly IInliningRounds _exposing = exposing ?? throw new ArgumentNullException(nameof(exposing));
    private readonly IInliningRounds _settling = settling ?? throw new ArgumentNullException(nameof(settling));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly IPassedObjectInliner _passed = passed ?? throw new ArgumentNullException(nameof(passed));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly INonEscapingAllocationReplacer _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IFusionGainDecider _gains = gains ?? throw new ArgumentNullException(nameof(gains));
    private readonly IFusedBodyFinisher _finisher = finisher ?? throw new ArgumentNullException(nameof(finisher));

    // How deep the calls an object is passed to may nest, all the plans of a fusion together.
    internal const int MaximumDepth = 8;

    public FusionAttempt Fuse(MethodInstanceModel method, CilMethodBody body, int maximumInstructions)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);

        // The common case costs one look at the instructions.
        if (!body.Instructions.Any(instruction => _constructions.Read(instruction) is not null)) return default;
        var exposed = _exposing.Inline(Validated(method, body));
        var (fused, broughtIn, depth) = _passed.Inline(method, exposed, maximumInstructions, MaximumDepth);
        if (fused is null) return new(null, broughtIn);
        if (depth == 0 && ReferenceEquals(exposed, body)) return default;

        // What the rules show can be enough by itself, as when the last call an object was passed to is inlined by them.
        var unfused = _objects.Rewrite(depth == 0 ? body : exposed);
        while (true)
        {
            var replaced = _objects.Rewrite(fused);
            var gained = _gains.Gains(unfused, replaced);
            if (!gained && (depth == MaximumDepth || ReferenceEquals(replaced, fused))) return new(null, broughtIn);

            // A struct the object held, as the enumerator of its source, is a local only now, and its methods inline like any
            // other local's. So is a reference it held: what the method knows of the source, the object's calls on it know.
            // What its last calls stored in it, as Dispose does, nothing reads any more.
            var settled = _settling.Inline(Validated(method, replaced));
            var finished = _finisher.Finish(settled, broughtIn, unfused);
            if (gained) return new(finished, broughtIn);
            var left = finished ?? settled;
            var next = _passed.Inline(method, _settling.Inline(Validated(method, left)), maximumInstructions, MaximumDepth - depth);
            broughtIn = Math.Max(broughtIn, next.BroughtIn);
            // Without a call left to plan, what the rules showed now can be enough, as it can at the start.
            if (next.Body is null || next.Depth == 0 && ReferenceEquals(next.Body, left)) return new(null, broughtIn);
            fused = next.Body;
            depth += Math.Max(1, next.Depth);
        }
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
