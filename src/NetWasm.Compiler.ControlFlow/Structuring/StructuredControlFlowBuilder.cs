// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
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

    public StructuredSequenceDraft Build(ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path) =>
        Build(state, start, stop, allowed, path, fallsOutTo: stop);

    // Falling out of the sequence goes on to fallsOutTo: its stop, or for a dispatcher's exit, where falling out of the
    // dispatcher goes.
    private StructuredSequenceDraft Build(ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        int? fallsOutTo)
    {
        var enclosingFallsOutTo = state.FallsOutTo;
        state.FallsOutTo = fallsOutTo;
        try
        {
            return BuildSequence(state, start, stop, allowed, path);
        }
        finally
        {
            state.FallsOutTo = enclosingFallsOutTo;
        }
    }

    private StructuredSequenceDraft BuildSequence(ControlFlowStructuringState state,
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
                break;
            }
            // Every reachable cycle is claimed by the natural-loop or SCC
            // analysis before sequence traversal begins. Keep the path set
            // solely for loop-continue recognition.

            path.Add(current.Value);

            var sequenceStep = _sequenceSteps.Execute(
                this, state, current.Value, stop, allowed, path, regions);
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
        return new StructuredSequenceDraft(regions.ToImmutable());
    }
    public StructuredDispatcherDraft Build(ControlFlowStructuringState state,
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
            return shell with
            {
                Exits = [.. shell.Exits.Select(exit =>
                    new StructuredDispatcherExitDraft(
                        exit.TargetBlock,
                        Build(state,
                            exit.TargetBlock,
                            stop: exitStop,
                            allowed,
                            [.. path],
                            fallsOutTo)))],
            };
        }
        finally
        {
            state.ActiveDispatchers.Pop();
        }
    }
}
