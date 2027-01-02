// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ExceptionGroupBuilder(
    IContinuationBoundaryFinder boundaries,
    IProtectedPartBuilder parts,
    IContinuationTargetPlanner targets,
    IContinuationJoiner joins,
    IContinuationBuilder continuations,
    IContinuationDispatchPlanner dispatch,
    IExceptionClauseBuilder clauses) : IExceptionGroupBuilder
{
    private readonly IContinuationBoundaryFinder _boundaries = boundaries ?? throw new ArgumentNullException(nameof(boundaries));
    private readonly IProtectedPartBuilder _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly IContinuationTargetPlanner _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IContinuationJoiner _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IContinuationBuilder _continuations = continuations ?? throw new ArgumentNullException(nameof(continuations));
    private readonly IContinuationDispatchPlanner _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
    private readonly IExceptionClauseBuilder _clauses = clauses ?? throw new ArgumentNullException(nameof(clauses));

    public IEnumerable<HeapCall<StructuredExceptionGroupDraft>> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        int continuationBoundary,
        HeapRecursion<StructuredExceptionGroupDraft> recursion)
    {
        var state = inputs.State;
        var children = inputs.Tree.Children[group];
        var childBoundaries = _boundaries.Find(inputs.Tree, children);
        // The children, the last first: a child's continuation that runs past the next child in its scope (a leave
        // to the condition of a loop that holds the next child) reaches that child's try, which it places as the
        // child's group, as the parent's own range does. Each built child's try entry names its group while the
        // earlier ones are built, and none once they are.
        var built = new Dictionary<ExceptionGroupSource, StructuredExceptionGroupDraft>(children.Length);
        var childEntries = new List<int>(children.Length);
        try
        {
            for (var index = children.Length - 1; index >= 0; index--)
            {
                yield return HeapCall.Call(Build(inputs, children[index], childBoundaries[index], recursion));
                var child = recursion.Result;
                built.Add(children[index], child);
                var entry = state.Graph.GetBlockAtOffset(child.TryOffset).Index;
                state.ExceptionGroupsByEntry.Add(entry, child);
                childEntries.Add(entry);
            }
        }
        finally
        {
            foreach (var entry in childEntries) state.ExceptionGroupsByEntry.Remove(entry);
        }
        var protectedParts = _parts.Build(inputs, group, built);
        var (continuationTargets, join) = _joins.Join(inputs, group, _targets.Plan(inputs, group, continuationBoundary), continuationBoundary);
        var normalContinuations = _continuations.Build(state, group, continuationTargets);
        var dispatcher = _dispatch.Plan(inputs, group, continuationBoundary, continuationTargets, normalContinuations);
        yield return HeapCall.Return(new StructuredExceptionGroupDraft(
            group.TryOffset,
            group.TryLength,
            protectedParts,
            _clauses.Build(inputs, group, built),
            dispatcher is null
                ? normalContinuations
                : [.. normalContinuations.Select(continuation => continuation with { Body = StructuredSequenceDraft.Empty })])
        {
            PendingContinuationDispatcher = dispatcher,
            ContinuationJoinBlock = join,
        });
    }
}
