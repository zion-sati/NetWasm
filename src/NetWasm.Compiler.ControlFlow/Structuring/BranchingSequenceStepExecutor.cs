// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Structures the conditional branch a block ends with, and goes on where its arms rejoin.
internal sealed class BranchingSequenceStepExecutor(
    IConditionalArmsReader arms,
    IBranchPlanner branches,
    IBranchDispatcherPlanner dispatchers,
    IElseIfChainFinder chainFinder,
    IElseIfChainStructurer chains,
    IConditionalDraftBuilder conditionals) : IStructuredSequenceStepExecutor
{
    private readonly IConditionalArmsReader _arms = arms ??
        throw new ArgumentNullException(nameof(arms));
    private readonly IBranchPlanner _branches = branches ??
        throw new ArgumentNullException(nameof(branches));
    private readonly IBranchDispatcherPlanner _dispatchers = dispatchers ??
        throw new ArgumentNullException(nameof(dispatchers));
    private readonly IElseIfChainFinder _chainFinder = chainFinder ??
        throw new ArgumentNullException(nameof(chainFinder));
    private readonly IElseIfChainStructurer _chains = chains ??
        throw new ArgumentNullException(nameof(chains));
    private readonly IConditionalDraftBuilder _conditionals = conditionals ??
        throw new ArgumentNullException(nameof(conditionals));

    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions)
    {
        var block = state.Graph.GetBlock(currentBlockOffset);
        if (_arms.Read(state.Graph, block) is not { } arms)
        {
            yield return HeapCall.Return<object?>(new StructuredSequenceStepResult(
                StructuredSequenceStepDisposition.NotHandled,
                currentBlockOffset));
            yield break;
        }
        if (arms.WhenTrue == arms.WhenFalse)
        {
            // Both edges reach the next block, as a branch to the next instruction does: the
            // condition is still evaluated, and consumed by an if whose arms are empty.
            regions.Add(_conditionals.Build(state, block, StructuredSequenceDraft.Empty, StructuredSequenceDraft.Empty));
            yield return Continue(arms.WhenTrue);
            yield break;
        }
        var branch = _branches.Plan(state, arms, stop, allowed);
        var join = branch.Join;
        if (branch.Overlaps)
        {
            var dispatcher = _dispatchers.Plan(state, currentBlockOffset, branch);
            yield return HeapCall.Call(structuredControlFlowBuilder.Structure(
                state,
                currentBlockOffset,
                dispatcher.Component,
                allowed,
                dispatcher.Join,
                [.. path]));
            regions.Add(state.Returned<StructuredDispatcherDraft>());
            yield return Continue(dispatcher.Join);
            yield break;
        }
        // An else-if chain is structured here instead of by recursing into the arms. Each arm is walked once, so a chain of
        // any length costs its size, and the chain ends where the next condition does not qualify; what follows is
        // structured as the recursion would.
        if (join is int chainJoin && _chainFinder.Find(state, block, arms, chainJoin, allowed) is { Count: > 0 } links)
        {
            yield return HeapCall.Call(_chains.Structure(structuredControlFlowBuilder, state, chainJoin, links, allowed, path));
            regions.Add(state.Returned<StructuredRegionDraft>());
        }
        else
        {
            yield return HeapCall.Call(structuredControlFlowBuilder.Structure(state, arms.WhenTrue, join, allowed, [.. path]));
            var whenTrue = state.Returned<StructuredSequenceDraft>();
            yield return HeapCall.Call(structuredControlFlowBuilder.Structure(state, arms.WhenFalse, join, allowed, [.. path]));
            var whenFalse = state.Returned<StructuredSequenceDraft>();
            regions.Add(_conditionals.Build(state, block, whenTrue, whenFalse));
        }
        yield return Continue(join);
    }

    private static HeapCall<object?> Continue(int? next) => HeapCall.Return<object?>(
        new StructuredSequenceStepResult(StructuredSequenceStepDisposition.Continue, next));
}
