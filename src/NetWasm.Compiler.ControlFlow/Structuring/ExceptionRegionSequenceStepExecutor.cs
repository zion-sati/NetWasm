// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class ExceptionRegionSequenceStepExecutor(
    IReachableSetOverlapClassifier reachableSetOverlaps,
    IDispatcherBoundaryClipper dispatcherBoundaries,
    ICommonReachableBlockFinder joins,
    IReachableBlockFinder reachableBlocks,
    IDispatcherFallthroughExitClassifier fallthroughExits,
    IContinuationDispatcherBuilder continuationDispatchers,
    IExceptionGroupEntryFinder exceptionGroupEntries,
    IDispatcherExitFinder dispatcherExits,
    IDispatcherCodeFinder dispatcherCode) : IStructuredSequenceStepExecutor
{
    private readonly IReachableSetOverlapClassifier _reachableSetOverlaps =
        reachableSetOverlaps ?? throw new ArgumentNullException(nameof(reachableSetOverlaps));
    private readonly IDispatcherBoundaryClipper _dispatcherBoundaries =
        dispatcherBoundaries ?? throw new ArgumentNullException(nameof(dispatcherBoundaries));
    private readonly ICommonReachableBlockFinder _joins =
        joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IReachableBlockFinder _reachableBlocks =
        reachableBlocks ?? throw new ArgumentNullException(nameof(reachableBlocks));
    private readonly IDispatcherFallthroughExitClassifier _fallthroughExits =
        fallthroughExits ?? throw new ArgumentNullException(nameof(fallthroughExits));
    private readonly IContinuationDispatcherBuilder _continuationDispatchers =
        continuationDispatchers ?? throw new ArgumentNullException(nameof(continuationDispatchers));
    private readonly IExceptionGroupEntryFinder _exceptionGroupEntries =
        exceptionGroupEntries ?? throw new ArgumentNullException(nameof(exceptionGroupEntries));
    private readonly IDispatcherExitFinder _dispatcherExits =
        dispatcherExits ?? throw new ArgumentNullException(nameof(dispatcherExits));
    private readonly IDispatcherCodeFinder _dispatcherCode = dispatcherCode ?? throw new ArgumentNullException(nameof(dispatcherCode));

    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions)
    {
        int? current = currentBlockOffset;

        if (_exceptionGroupEntries.Find(state, current.Value) is { } exceptionGroup)
        {
            yield return HeapCall.Call(Placed(structuredControlFlowBuilder, state, exceptionGroup, stop));
            exceptionGroup = state.Returned<StructuredExceptionGroupDraft>();
            var fallthroughTarget = exceptionGroup.NormalContinuations.IsEmpty
                ? (int?)null
                : state.Graph.GetBlockAtOffset(
                    exceptionGroup.NormalContinuations[0].TargetOffset).Index;
            var dispatcherContinuations =
                exceptionGroup.ContinuationDispatcher is null &&
                state.ActiveDispatchers.TryPeek(
                    out var activeDispatcher)
                ? exceptionGroup.NormalContinuations
                    .Select((continuation, index) => new
                    {
                        Index = index,
                        Target = state.Graph.GetBlockAtOffset(
                            continuation.TargetOffset).Index,
                    })
                    .Where(continuation => activeDispatcher.Contains(continuation.Target))
                    .Select(continuation => continuation.Index)
                    .ToImmutableHashSet()
                : [];
            // A dispatcher that holds the protected block too takes its continuation on itself, unless the code ends where
            // that starts, which it falls out to. One that starts after the block is laid out there, as any other code
            // after it is: the continuation's own copy ends where the next protected block starts, which may be inside
            // that dispatcher.
            // Where a group's continuations meet, each has code of its own up to there, the first too, and the sequence goes
            // on there. One that starts where the sequence stops has no code in it.
            var continuationJoin = exceptionGroup.ContinuationDispatcher is null ? exceptionGroup.ContinuationJoinBlock : null;
            var fallthroughContinuation = continuationJoin is null &&
                fallthroughTarget is int target &&
                (target == stop || allowed.Contains(target)) &&
                !path.Contains(target) &&
                (target == stop || !(state.DispatchersByNode.TryGetValue(target, out var holding) && holding.Contains(current.Value))) &&
                !dispatcherContinuations.Contains(0)
                    ? 0
                    : (int?)null;
            regions.Add(new StructuredExceptionRegionDraft(
                exceptionGroup,
                fallthroughContinuation)
            {
                DispatcherContinuations = dispatcherContinuations,
            });
            if (exceptionGroup.ContinuationDispatcher is { } continuationDispatcher)
            {
                regions.Add(continuationDispatcher);
                current = exceptionGroup.ContinuationJoinBlock;
            }
            else if (continuationJoin is int join)
            {
                current = dispatcherContinuations.Count == exceptionGroup.NormalContinuations.Length ? null : join;
            }
            else
            {
                current = fallthroughContinuation is int index
                    ? state.Graph.GetBlockAtOffset(
                        exceptionGroup.NormalContinuations[index].TargetOffset).Index
                    : null;
            }
            yield return HeapCall.Return<object?>(new StructuredSequenceStepResult(
                StructuredSequenceStepDisposition.Continue,
                current));
            yield break;
        }

        if (state.DispatchersByNode.TryGetValue(current.Value, out var dispatcher))
        {
            dispatcher = _dispatcherCode.Find(state, _dispatcherBoundaries.Clip(dispatcher, allowed, stop), current.Value, stop, allowed);
            // Exception-region validation rejects direct branches across a
            // protected boundary. Leave edges terminate the current sequence,
            // so an SCC claimed by this table is always contained in `allowed`.
            var inRegionExits = _dispatcherExits.Find(state.Graph, dispatcher).Where(allowed.Contains).ToArray();
            // A dispatcher extension can own a leave block whose target is
            // beyond the protected region. Retain that target as an empty
            // dispatcher exit so emission leaves the dispatcher and allows
            // the exception-region cleanup to run.
            // An exit that falls out of the allowed blocks ends this sequence, so the in-region exits continue to the
            // sequence's stop rather than to a join that the falling exit would also reach. Exits that never meet, as
            // when one throws, go no farther than the stop either: the sequence around this one goes on from there. Past
            // it, a loop's back edge would reach the code before the dispatcher and take it in a second time, and each
            // exit would lay out the rest of the method again, which multiplies with every such loop.
            var exitsEnd = (_fallthroughExits.Classify(state, dispatcher, allowed)
                ? null
                : _joins.Find(state,
                    inRegionExits,
                    stop,
                    allowed)) ?? stop;
            var dispatcherComponent = _reachableSetOverlaps.Overlaps(
                [.. inRegionExits.Select(exit =>
                    _reachableBlocks.Find(state, exit, exitsEnd, allowed))])
                ? _dispatcherCode.Find(state, _reachableBlocks.Find(state, current.Value, exitsEnd, allowed), current.Value, exitsEnd, allowed)
                : dispatcher;
            yield return HeapCall.Call(structuredControlFlowBuilder.Structure(
                state,
                current.Value,
                dispatcherComponent,
                allowed,
                exitsEnd,
                [.. path]));
            regions.Add(state.Returned<StructuredDispatcherDraft>());
            current = exitsEnd;
            yield return HeapCall.Return<object?>(new StructuredSequenceStepResult(
                StructuredSequenceStepDisposition.Continue,
                current));
            yield break;
        }

        yield return HeapCall.Return<object?>(new StructuredSequenceStepResult(
            StructuredSequenceStepDisposition.NotHandled,
            current));
    }

    // A group whose continuations run past the next protected block needs a dispatcher over the code to the method's
    // end, which holds the later groups' continuations too. Laid out inside a dispatcher that holds all of its own
    // continuations, a group leaves for them through that dispatcher, as a group with no dispatcher of its own does;
    // laying out its own as well would repeat the code after it inside each enclosing one, doubling the method's code
    // with each such group (a using block with a return, ten times in a row, gave 1,024 copies of the last one). A
    // continuation at the place where the sequence around the group stops needs neither: the code falls out to it. One of
    // its own would start after the group, so code of a loop before the group would be missing from it. Laid out on its
    // own, a group has its dispatcher built here. Each form is made once per group, however often it is placed.
    // Returns the StructuredExceptionGroupDraft to place.
    private IEnumerable<HeapCall<object?>> Placed(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        StructuredExceptionGroupDraft group,
        int? stop)
    {
        if (group.PendingContinuationDispatcher is not { } pending)
        {
            yield return HeapCall.Return<object?>(group);
            yield break;
        }
        if (state.ActiveDispatchers.TryPeek(out var enclosing) &&
            group.NormalContinuations.Select(continuation => state.Graph.GetBlockAtOffset(continuation.TargetOffset).Index)
                .All(target => target == stop || enclosing.Contains(target)))
        {
            if (!state.EnclosedExceptionGroups.TryGetValue(group, out var enclosed))
            {
                state.EnclosedExceptionGroups.Add(group, enclosed = group with
                {
                    PendingContinuationDispatcher = null,
                });
            }
            yield return HeapCall.Return<object?>(enclosed);
            yield break;
        }
        if (!state.DispatchedExceptionGroups.TryGetValue(group, out var dispatched))
        {
            yield return HeapCall.Call(_continuationDispatchers.Structure(
                structuredControlFlowBuilder,
                state,
                pending));
            var dispatch = state.Returned<ContinuationDispatch>();
            state.DispatchedExceptionGroups.Add(group, dispatched = group with
            {
                ContinuationDispatcher = dispatch.Dispatcher,
                ContinuationJoinBlock = dispatch.Join,
                PendingContinuationDispatcher = null,
            });
        }
        yield return HeapCall.Return<object?>(dispatched);
    }
}
