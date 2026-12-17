// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Draft;

internal sealed class StructuredControlFlowOccurrenceCollector : IStructuredControlFlowOccurrenceCollector
{
    public ImmutableArray<StructuredControlFlowBlockOccurrence> Collect(StructuredSequenceDraft sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var collection = new Collection();
        collection.Visit(sequence);
        return collection.Occurrences.ToImmutable();
    }

    // The occurrences in reading order, without recursion: a conditional's or loop's condition before its bodies, a
    // post-test loop's after its body, a dispatcher's blocks before its exits, and each exception group's code once,
    // where its first region is.
    private sealed class Collection : StructuredSequenceDraftVisitor
    {
        private readonly HashSet<StructuredExceptionGroupDraft> _visitedGroups = new(ReferenceEqualityComparer.Instance);

        public ImmutableArray<StructuredControlFlowBlockOccurrence>.Builder Occurrences { get; } =
            ImmutableArray.CreateBuilder<StructuredControlFlowBlockOccurrence>();

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredBlockDraft block:
                    Add(block.Block.Index, block.IsOriginal);
                    break;
                case StructuredSwitchDraft table:
                    Add(table.Head.Index, table.IsOriginal);
                    foreach (var block in table.Chain)
                    {
                        Add(block.Index, table.IsOriginal);
                    }
                    break;
                case StructuredExceptionRegionDraft exception:
                    Collect(exception.Group);
                    break;
            }
        }

        protected override void Enter(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredIfDraft conditional:
                    Add(conditional.ConditionBlock.Index, conditional.IsOriginal);
                    break;
                case StructuredLoopDraft { ConditionBlock: { } condition } loop:
                    Add(condition.Index, loop.IsOriginal);
                    break;
                case StructuredDispatcherDraft dispatcher:
                    foreach (var block in dispatcher.Blocks)
                    {
                        Add(block.Block.Index, block.IsOriginal);
                    }
                    break;
            }
        }

        protected override void EnterBody(StructuredRegionDraft region, int index)
        {
            if (region is StructuredPostTestLoopDraft loop && index == 1)
            {
                Add(loop.ConditionBlock.Index, loop.IsOriginal);
            }
        }

        private void Collect(StructuredExceptionGroupDraft group)
        {
            if (!_visitedGroups.Add(group))
            {
                return;
            }

            foreach (var part in group.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredExceptionCodeDraft code:
                        Schedule(code.Body);
                        break;
                    case StructuredNestedExceptionGroupDraft nested:
                        Schedule(() => Collect(nested.Group));
                        break;
                    default:
                        throw new InvalidOperationException("Unsupported structured exception part.");
                }
            }

            foreach (var clause in group.Clauses)
            {
                if (clause.FilterBody is not null)
                {
                    Schedule(clause.FilterBody);
                }
                Schedule(clause.HandlerBody);
            }

            foreach (var continuation in group.NormalContinuations)
            {
                Schedule(continuation.Body);
            }

            if (group.ContinuationDispatcher is not null)
            {
                Schedule(new StructuredSequenceDraft([group.ContinuationDispatcher]));
            }
        }

        private void Add(int block, bool preferred) =>
            Occurrences.Add(new StructuredControlFlowBlockOccurrence(block, Occurrences.Count, preferred));
    }
}
