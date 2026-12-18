// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Draft = NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredControlFlowProjector : IStructuredControlFlowProjector
{
    public StructuredSequence Project(
        Draft.StructuredSequenceDraft sequence,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft? activeGroup)
        => ProjectSequence(sequence, method, definitions, groupIds, activeGroup);

    public StructuredExceptionPart Project(
        Draft.StructuredExceptionPartDraft part,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft activeGroup)
        => ProjectPart(part, method, definitions, groupIds, activeGroup);

    private static StructuredExceptionPart ProjectPart(
        Draft.StructuredExceptionPartDraft part,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft activeGroup) => part switch
        {
            Draft.StructuredExceptionCodeDraft code => new StructuredExceptionCode(
                ProjectSequence(code.Body, method, definitions, groupIds, activeGroup)),
            Draft.StructuredNestedExceptionGroupDraft nested => new StructuredNestedExceptionGroup(groupIds[nested.Group]),
            _ => throw new InvalidOperationException("Unknown legacy exception part."),
        };

    private static StructuredSequence ProjectSequence(
        Draft.StructuredSequenceDraft sequence,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft? activeGroup) =>
        new SequenceProjection(method, definitions, groupIds, activeGroup).Rebuild(sequence);

    // A draft sequence's regions as structured regions, without recursion: an occurrence's role and continuation come
    // from its definition and the active group. A conditional's or loop's condition is projected before its bodies, a
    // post-test loop's after its body, and a dispatcher's blocks before its exits.
    private sealed class SequenceProjection(
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft? activeGroup) :
        Draft.StructuredSequenceDraftRebuilder<StructuredRegion, StructuredSequence, Projected>
    {
        protected override StructuredRegion RebuildLeaf(Draft.StructuredRegionDraft region) => region switch
        {
            Draft.StructuredBlockDraft block => new StructuredCode(Occurrence(block.Block, block.IsOriginal)),
            Draft.StructuredLoopBreakDraft => new StructuredLoopBreak(),
            Draft.StructuredLoopContinueDraft => new StructuredLoopContinue(),
            Draft.StructuredDispatcherContinueDraft continuation =>
                new StructuredDispatcherContinue(new(continuation.TargetBlock)),
            Draft.StructuredLabelBranchDraft branch => new StructuredLabelBranch(new(branch.TargetBlock)),
            Draft.StructuredSwitchDraft table => new StructuredSwitch(
                Occurrence(table.Head, table.IsOriginal),
                [.. table.Chain.Select(block => Occurrence(block, table.IsOriginal))],
                [.. table.Cases.Select(target => new StructuredBlockId(target))],
                new(table.Default)),
            Draft.StructuredExceptionRegionDraft exception => new StructuredExceptionRegion(
                groupIds[exception.Group],
                exception.FallthroughContinuationIndex is int continuation ? new(continuation) : null)
            {
                DispatcherContinuations = exception.DispatcherContinuations
                    .Select(index => new StructuredContinuationId(index))
                    .ToImmutableHashSet(),
            },
            _ => throw new InvalidOperationException("Unknown legacy structured region."),
        };

        protected override Projected Begin(Draft.StructuredRegionDraft region) => region switch
        {
            Draft.StructuredIfDraft conditional => new(Occurrence(conditional.ConditionBlock, conditional.IsOriginal), default),
            Draft.StructuredLoopDraft loop => new(
                loop.ConditionBlock is { } condition ? Occurrence(condition, loop.IsOriginal) : null,
                default),
            Draft.StructuredDispatcherDraft dispatcher => new(null, [.. dispatcher.Blocks.Select(block =>
                new StructuredDispatcherBlock(
                    Occurrence(block.Block, block.IsOriginal),
                    block.WhenTrue is int whenTrue ? new(whenTrue) : null,
                    block.WhenFalse is int whenFalse ? new(whenFalse) : null))]),
            _ => default,
        };

        protected override Projected EnterBody(Draft.StructuredRegionDraft region, int index, Projected state) =>
            region is Draft.StructuredPostTestLoopDraft loop && index == 1
                ? new(Occurrence(loop.ConditionBlock, loop.IsOriginal), default)
                : state;

        protected override StructuredRegion RebuildRegion(
            Draft.StructuredRegionDraft region,
            StructuredSequence[] bodies,
            Projected state) => region switch
            {
                Draft.StructuredLabeledBlockDraft block => new StructuredLabeledBlock(new(block.NextBlock), bodies[0])
                {
                    Origin = block.OriginBlock is int origin ? new(origin) : null,
                },
                Draft.StructuredLabeledLoopDraft loop => new StructuredLabeledLoop(new(loop.HeaderBlock), bodies[0])
                {
                    Origin = loop.OriginBlock is int origin ? new(origin) : null,
                },
                Draft.StructuredDispatcherDraft dispatcher => new StructuredDispatcher(
                    dispatcher.EntryBlock is int entry ? new(entry) : null,
                    state.Blocks,
                    dispatcher.Exits.Select((exit, index) => new StructuredDispatcherExit(
                        new(exit.TargetBlock),
                        bodies[index])).ToImmutableArray()),
                Draft.StructuredIfDraft => new StructuredIf(state.Condition!, bodies[0], bodies[1]),
                Draft.StructuredLoopDraft loop => new StructuredLoop(
                    state.Condition,
                    loop.ContinueWhenConditionTrue,
                    bodies[0],
                    bodies[1],
                    bodies[2]),
                // Only a region with bodies is rebuilt here, and the last kind of those is a post-test loop.
                _ => new StructuredPostTestLoop(
                    bodies[0],
                    state.Condition!,
                    ((Draft.StructuredPostTestLoopDraft)region).ContinueWhenConditionTrue,
                    bodies[1],
                    bodies[2]),
            };

        protected override StructuredSequence CreateSequence(
            ImmutableArray<StructuredRegion> regions,
            Draft.StructuredSequenceDraft original) => new(regions);

        private StructuredBlockOccurrence Occurrence(BasicBlock block, bool isOriginal) =>
            StructuredControlFlowProjector.Occurrence(block, isOriginal, method, definitions, activeGroup);
    }

    // A conditional's or loop's condition, or a dispatcher's blocks, projected before the region's bodies are.
    private readonly record struct Projected(
        StructuredBlockOccurrence? Condition,
        ImmutableArray<StructuredDispatcherBlock> Blocks);

    public StructuredDispatcher Project(
        Draft.StructuredDispatcherDraft dispatcher,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft? activeGroup)
        => ProjectDispatcher(dispatcher, method, definitions, groupIds, activeGroup);

    private static StructuredDispatcher ProjectDispatcher(
        Draft.StructuredDispatcherDraft dispatcher,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        ImmutableDictionary<Draft.StructuredExceptionGroupDraft, StructuredExceptionGroupId> groupIds,
        Draft.StructuredExceptionGroupDraft? activeGroup) => new(
            dispatcher.EntryBlock is int entry ? new(entry) : null,
            dispatcher.Blocks.Select(block => new StructuredDispatcherBlock(
                Occurrence(block.Block, block.IsOriginal, method, definitions, activeGroup),
                block.WhenTrue is int whenTrue ? new(whenTrue) : null,
                block.WhenFalse is int whenFalse ? new(whenFalse) : null)).ToImmutableArray(),
            dispatcher.Exits.Select(exit => new StructuredDispatcherExit(
                new(exit.TargetBlock),
                ProjectSequence(exit.Body, method, definitions, groupIds, activeGroup))).ToImmutableArray());

    private static StructuredBlockOccurrence Occurrence(
        BasicBlock block,
        bool isOriginal,
        Draft.StructuredMethodDraft method,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> definitions,
        Draft.StructuredExceptionGroupDraft? activeGroup)
    {
        var id = new StructuredBlockId(block.Index);
        var definition = definitions[id];
        var routingLeave = !isOriginal && activeGroup is null && definition.Exit is StructuredLeaveExit;
        var role = (isOriginal, routingLeave) switch
        {
            (true, _) => StructuredBlockRole.Owner,
            (false, true) => StructuredBlockRole.RoutingReplica,
            _ => StructuredBlockRole.ExecutingReplica,
        };
        StructuredContinuationId? continuation = null;
        if (!routingLeave && definition.Exit is StructuredLeaveExit leave && activeGroup is { } legacyGroup)
        {
            var targetOffset = method.ValidatedGraph.Graph.GetBlock(leave.Target.Value).StartOffset;
            var index = -1;
            for (var candidateIndex = 0; candidateIndex < legacyGroup.NormalContinuations.Length; candidateIndex++)
            {
                if (legacyGroup.NormalContinuations[candidateIndex].TargetOffset == targetOffset)
                {
                    index = candidateIndex;
                    break;
                }
            }
            if (index >= 0) continuation = new(index);
        }
        return new(id, role, continuation);
    }

}
