// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

// Every block, label, continuation and group a method's structured code names, checked where it names it.
internal sealed class StructuredTargetValidator(
    IStructuredBlockTableValidator blocks,
    IStructuredLeafValidator leaves,
    IStructuredRegionValidator regions,
    IStructuredHandlerEndValidator handlerEnds) : IStructuredTargetValidator
{
    private readonly IStructuredBlockTableValidator _blocks =
        blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IStructuredLeafValidator _leaves =
        leaves ?? throw new ArgumentNullException(nameof(leaves));
    private readonly IStructuredRegionValidator _regions =
        regions ?? throw new ArgumentNullException(nameof(regions));
    private readonly IStructuredHandlerEndValidator _handlerEnds =
        handlerEnds ?? throw new ArgumentNullException(nameof(handlerEnds));

    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        _blocks.Validate(method);
        new Validation(method, _leaves, _regions, _handlerEnds)
            .Walk(method.Body, new StructuredValidationScope(null, 0, 0, []));
    }

    // The checks over the method's structured code, walked without recursion: an exception group's code is scheduled
    // where its region is, once per group and the form of the region that reaches it.
    private sealed class Validation(
        StructuredMethod method,
        IStructuredLeafValidator leaves,
        IStructuredRegionValidator regions,
        IStructuredHandlerEndValidator handlerEnds) : StructuredSequenceWalker<StructuredValidationScope>
    {
        private readonly HashSet<(
            StructuredExceptionGroupId Group,
            StructuredContinuationId? FallthroughContinuation,
            string DispatcherContinuations,
            bool HasLoop,
            bool HasDispatcher)> _visitedGroups = [];

        protected override void VisitLeaf(StructuredRegion region, StructuredValidationScope scope)
        {
            leaves.Validate(region, method, scope);
            if (region is StructuredExceptionRegion exception)
            {
                VisitGroup(
                    exception.Group,
                    exception.FallthroughContinuation,
                    exception.DispatcherContinuations,
                    scope.LoopDepth,
                    scope.DispatcherDepth);
            }
        }

        protected override void Enter(StructuredRegion region, StructuredValidationScope scope) =>
            regions.Validate(region, method, scope);

        protected override StructuredValidationScope EnterBody(
            StructuredRegion region, int index, StructuredValidationScope scope)
        {
            switch (region)
            {
                // A loop's body and continue body are inside it; its exit body follows it.
                case StructuredLoop or StructuredPostTestLoop when index < 2:
                    return scope with { LoopDepth = scope.LoopDepth + 1 };
                case StructuredLabeledBlock block:
                    return scope with { Labels = scope.Labels.Add(block.Next) };
                case StructuredLabeledLoop loop:
                    return scope with { Labels = scope.Labels.Add(loop.Header) };
                case StructuredDispatcher dispatcher:
                    // An exit's code is emitted with the code around the dispatcher and sees its labels. A group's
                    // continuation dispatcher is built before the group is placed, so its exits branch to none
                    // (checked from its group).
                    method.RequireBlock(dispatcher.Exits[index].Target);
                    return scope with { DispatcherDepth = scope.DispatcherDepth + 1 };
                default:
                    return scope;
            }
        }

        private void VisitGroup(
            StructuredExceptionGroupId groupId,
            StructuredContinuationId? fallthroughContinuation,
            IReadOnlySet<StructuredContinuationId> dispatcherContinuations,
            int loopDepth,
            int dispatcherDepth)
        {
            if (!_visitedGroups.Add((
                    groupId,
                    fallthroughContinuation,
                    string.Join(',', dispatcherContinuations
                        .Select(continuation => continuation.Value)
                        .Order()),
                    loopDepth > 0,
                    dispatcherDepth > 0)))
            {
                return;
            }

            var group = method.ExceptionGroups[groupId];
            var inside = new StructuredValidationScope(groupId, 0, 0, []);
            foreach (var part in group.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredExceptionCode code:
                        Schedule(code.Body, inside);
                        break;
                    case StructuredNestedExceptionGroup nested:
                        Schedule(() =>
                        {
                            if (!method.ExceptionGroups.ContainsKey(nested.Group))
                                throw new InvalidOperationException("A nested exception part references an unknown group.");
                            VisitGroup(nested.Group, null, new HashSet<StructuredContinuationId>(), 0, 0);
                        });
                        break;
                }
            }

            foreach (var clause in group.Clauses)
            {
                if (clause.FilterBody is not null)
                    Schedule(clause.FilterBody, inside);
                Schedule(clause.HandlerBody, inside);
                if (clause.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
                    Schedule(() => handlerEnds.Validate(clause.HandlerBody, method));
            }

            if (group.ContinuationDispatcher is null)
            {
                foreach (var continuation in group.NormalContinuations)
                {
                    if (continuation.Id == fallthroughContinuation ||
                        dispatcherContinuations.Contains(continuation.Id) ||
                        RoutesThroughParent(group, continuation, method))
                    {
                        continue;
                    }
                    Schedule(continuation.Body, new StructuredValidationScope(group.Parent, loopDepth, 0, []));
                }
            }

            if (group.ContinuationDispatcher is not null)
                Schedule(
                    new StructuredSequence([group.ContinuationDispatcher]),
                    new StructuredValidationScope(group.Parent, loopDepth, dispatcherDepth, []));
        }

        private static bool RoutesThroughParent(
            StructuredExceptionGroup group,
            StructuredExceptionContinuation continuation,
            StructuredMethod method) =>
            group.Parent is { } parent &&
            method.ExceptionGroups[parent].NormalContinuations.Any(candidate =>
                candidate.Target == continuation.Target);
    }
}
