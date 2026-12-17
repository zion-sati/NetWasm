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

internal sealed class StructuredControlFlowBuilder(
    IExceptionAwareDispatcherShellBuilder exceptionAwareDispatcherShells,
    IStructuredSequenceStepExecutor sequenceSteps) : IStructuredControlFlowBuilder
{
    private readonly IExceptionAwareDispatcherShellBuilder _exceptionAwareDispatcherShells =
        exceptionAwareDispatcherShells ??
        throw new ArgumentNullException(nameof(exceptionAwareDispatcherShells));
    private readonly IStructuredSequenceStepExecutor _sequenceSteps = sequenceSteps ??
        throw new ArgumentNullException(nameof(sequenceSteps));

    public IEnumerable<HeapCall<object?>> Structure(ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path) =>
        StructureSequence(state, start, stop, allowed, path, fallsOutTo: stop);

    // Falling out of the sequence goes on to fallsOutTo: its stop, or for a dispatcher's exit, where falling out of the
    // dispatcher goes.
    private IEnumerable<HeapCall<object?>> StructureSequence(ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        int? fallsOutTo)
    {
        var enclosingFallsOutTo = state.FallsOutTo;
        state.FallsOutTo = fallsOutTo;
        // A sequence nested in one that falls out to the same block takes that block's label over while it is built.
        var enclosingExit = default((int Scope, int Loops));
        var hasEnclosingExit = fallsOutTo is int exit && state.SequenceExits.TryGetValue(exit, out enclosingExit);
        if (fallsOutTo is int registered)
        {
            state.SequenceExits[registered] = (state.LabelScope, state.LoopExitTargets.Count);
        }
        try
        {
            yield return HeapCall.Call(BuildRegions(state, start, stop, allowed, path));
            var built = state.Returned<StructuredSequenceDraft>();
            // Code in a loop nested in the sequence that leaves for where it falls out to branches to the label ending
            // it, so the branch goes on to that block as falling out of the sequence does.
            yield return HeapCall.Return<object?>(fallsOutTo is int target && state.BranchedSequenceExits.Remove(target)
                ? new StructuredSequenceDraft([new StructuredLabeledBlockDraft(target, built)])
                : built);
        }
        finally
        {
            state.FallsOutTo = enclosingFallsOutTo;
            if (fallsOutTo is int restored)
            {
                if (hasEnclosingExit)
                {
                    state.SequenceExits[restored] = enclosingExit;
                }
                else
                {
                    state.SequenceExits.Remove(restored);
                }
            }
        }
    }

    private IEnumerable<HeapCall<object?>> BuildRegions(ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path)
    {
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var current = start;
        while (current is not null && current != stop)
        {
            if (state.ActiveDispatchers.TryPeek(out var activeDispatcher) &&
                            activeDispatcher.Contains(current.Value))
            {
                regions.Add(new StructuredDispatcherContinueDraft(current.Value));
                break;
            }
            if (state.LoopExitTargets.TryPeek(out var loopExit) && current == loopExit)
            {
                regions.Add(new StructuredLoopBreakDraft());
                break;
            }
            if (state.LoopContinueTargets.TryPeek(out var loopContinue) &&
                current == loopContinue && path.Count != 0)
            {
                regions.Add(new StructuredLoopContinueDraft());
                break;
            }
            if (!allowed.Contains(current.Value))
            {
                // An enclosing loop's exit, reached inside a loop nested in it: ending the sequence here would continue
                // the inner loop, so the code branches to the label after the enclosing loop. Where falling out of the
                // sequence reaches the exit anyway (a dispatcher's exit, when the dispatcher ends the loop's exit code),
                // the sequence just ends.
                if (current != state.FallsOutTo &&
                    state.EnclosingLoopExits.TryGetValue(current.Value, out var scope) && scope == state.LabelScope)
                {
                    regions.Add(new StructuredLabelBranchDraft(current.Value));
                    state.BranchedLoopExits.Add(current.Value);
                }
                // Where an enclosing sequence falls out to, reached inside a loop nested in it: the code branches to the
                // label ending that sequence (ControlFlowStructuringState.SequenceExits).
                else if (current != state.FallsOutTo &&
                    state.SequenceExits.TryGetValue(current.Value, out var exit) && exit.Scope == state.LabelScope &&
                    exit.Loops < state.LoopExitTargets.Count)
                {
                    regions.Add(new StructuredLabelBranchDraft(current.Value));
                    state.BranchedSequenceExits.Add(current.Value);
                }
                break;
            }
            // Every reachable cycle is claimed by the natural-loop or SCC
            // analysis before sequence traversal begins. Keep the path set
            // solely for loop-continue recognition.

            path.Add(current.Value);

            yield return HeapCall.Call(_sequenceSteps.Structure(
                this, state, current.Value, stop, allowed, path, regions));
            var sequenceStep = state.Returned<StructuredSequenceStepResult>();
            if (sequenceStep.Disposition == StructuredSequenceStepDisposition.Continue)
            {
                current = sequenceStep.NextBlockOffset;
                continue;
            }


            var block = state.Graph.GetBlock(current.Value);
            var successors = state.Graph.Successors[current.Value];
            if (state.BoundaryOwnedBlocks.Contains(block.Index))
            {
                state.BoundaryClaimedBlockBodies.Add(block.Index);
            }

            regions.Add(new StructuredBlockDraft(
                block,
                !state.ContinuationOwnedBlocks.Contains(block.Index) &&
                state.ClaimedBlockBodies.Add(block.Index)));
            current = successors.Length == 0 ? null : successors[0];
        }
        yield return HeapCall.Return<object?>(new StructuredSequenceDraft(regions.ToImmutable()));
    }

    public IEnumerable<HeapCall<object?>> Structure(ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> allowed,
        int? exitStop,
        HashSet<int> path)
    {
        // The dispatcher's blocks are emitted inside its loop, apart from the code around it, so they start their own
        // label scope. Its exits are emitted where the code around it is (the branches out of the loop keep their
        // depths), so an exit can branch to a label after an enclosing loop it leaves.
        // Falling out of an exit goes where falling out of the dispatcher goes: to its join, or when it has none, where
        // the sequence it ends falls out to.
        var fallsOutTo = exitStop ?? state.FallsOutTo;
        var enclosingScope = state.BeginLabelScope();
        ExceptionAwareDispatcherShell shellBuild;
        try
        {
            shellBuild = _exceptionAwareDispatcherShells.Build(state, entry, component, allowed, exitStop);
        }
        finally
        {
            state.EndLabelScope(enclosingScope);
        }
        var shell = shellBuild.Dispatcher;
        state.ActiveDispatchers.Push(shellBuild.OwnedBlocks);
        try
        {
            var exits = ImmutableArray.CreateBuilder<StructuredDispatcherExitDraft>(shell.Exits.Length);
            foreach (var exit in shell.Exits)
            {
                yield return HeapCall.Call(StructureSequence(state,
                    exit.TargetBlock,
                    stop: exitStop,
                    allowed,
                    [.. path],
                    fallsOutTo));
                exits.Add(new StructuredDispatcherExitDraft(
                    exit.TargetBlock,
                    state.Returned<StructuredSequenceDraft>()));
            }
            yield return HeapCall.Return<object?>(shell with { Exits = exits.MoveToImmutable() });
        }
        finally
        {
            state.ActiveDispatchers.Pop();
        }
    }
}
