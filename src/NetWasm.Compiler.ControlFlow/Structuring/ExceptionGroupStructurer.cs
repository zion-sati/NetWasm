// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class ExceptionGroupStructurer(
    IExceptionGroupSourceReader sources,
    IExceptionGroupTreeBuilder trees,
    INestedFlowClassifier nestedFlows,
    ILoopCrossedPartFinder crossedParts,
    IExceptionGroupLeaveTargetFinder leaveTargets,
    IExceptionGroupBuilder groups) : IExceptionGroupStructurer
{
    private readonly IExceptionGroupSourceReader _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly IExceptionGroupTreeBuilder _trees = trees ?? throw new ArgumentNullException(nameof(trees));
    private readonly INestedFlowClassifier _nestedFlows = nestedFlows ?? throw new ArgumentNullException(nameof(nestedFlows));
    private readonly ILoopCrossedPartFinder _crossedParts = crossedParts ?? throw new ArgumentNullException(nameof(crossedParts));
    private readonly IExceptionGroupLeaveTargetFinder _leaveTargets = leaveTargets ?? throw new ArgumentNullException(nameof(leaveTargets));
    private readonly IExceptionGroupBuilder _groups = groups ?? throw new ArgumentNullException(nameof(groups));

    public ImmutableArray<StructuredExceptionGroupDraft> Structure(ControlFlowStructuringState state,
        ImmutableArray<CilExceptionRegion> regions)
    {
        if (regions.IsEmpty)
        {
            return [];
        }
        var tree = _trees.Build(_sources.Read(state.Graph, regions));
        NestedFlowGroup[] flows =
        [
            .. tree.Groups.Select(group => new NestedFlowGroup(
                group,
                [.. tree.Children[group].Where(child => tree.Placements[child].Scope.Kind == ExceptionScopeKind.Protected)])),
        ];
        // Which groups' protected code needs dynamic nesting, for all groups at once: each edge is read once.
        var oneRangeGroups = _nestedFlows.Classify(state, flows).Concat(_crossedParts.Find(state, flows)).ToHashSet();
        var methodEnd = state.Graph.MethodBody.Instructions[^1].NextOffset;
        var inputs = new ExceptionGroupInputs(state, tree, oneRangeGroups, _leaveTargets.Find(state, tree), methodEnd);
        // Groups nest as deep as the method's trys, and the browser compiler builds them on the engine's stack: each
        // group is built by an iterator on a heap stack, its children before the rest of it, as a recursion would.
        var recursion = new HeapRecursion<StructuredExceptionGroupDraft>();
        var topLevel = tree.TopLevel;
        var built = new StructuredExceptionGroupDraft[topLevel.Count];
        // The last first: each names its try's entry while the ones before it are built.
        for (var index = topLevel.Count - 1; index >= 0; index--)
        {
            var boundary = index + 1 < topLevel.Count ? topLevel[index + 1].TryOffset : methodEnd;
            built[index] = recursion.Run(_groups.Build(inputs, topLevel[index], boundary, recursion));
            state.ExceptionGroupsByEntry[state.Graph.GetBlockAtOffset(built[index].TryOffset).Index] = built[index];
        }
        return [.. built];
    }
}
