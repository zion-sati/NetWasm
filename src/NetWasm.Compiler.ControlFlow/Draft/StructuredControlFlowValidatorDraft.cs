// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Draft;

internal sealed class StructuredControlFlowValidatorDraft : IStructuredControlFlowValidatorDraft
{
    public void Validate(StructuredMethodDraft method)
    {
        ArgumentNullException.ThrowIfNull(method);

        var occurrences = new Dictionary<int, int>();
        var owners = new Dictionary<int, int>();
        new Census(occurrences, owners).Visit(method.Body);

        var reachable = method.ValidatedGraph.Graph.ReachableBlocks;
        var missing = reachable.Where(block => !occurrences.ContainsKey(block)).Order().ToArray();
        var foreign = occurrences.Keys.Where(block => !reachable.Contains(block)).Order().ToArray();
        var invalidOwners = reachable
            .Where(block => owners.GetValueOrDefault(block) != 1)
            .Order()
            .ToArray();

        if (missing.Length != 0 || foreign.Length != 0 || invalidOwners.Length != 0)
        {
            throw new StructuredMethodValidationException(new(
                $"Invalid structured control flow: missing [{string.Join(", ", missing)}], " +
                $"foreign [{string.Join(", ", foreign)}], ownership [{string.Join(", ", invalidOwners)}]."));
        }
    }

    // Counts each block's occurrences and owning occurrences, without recursion, visiting each exception group once.
    private sealed class Census(Dictionary<int, int> occurrences, Dictionary<int, int> owners) :
        StructuredSequenceDraftVisitor
    {
        private readonly HashSet<StructuredExceptionGroupDraft> _visitedGroups = new(ReferenceEqualityComparer.Instance);

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredBlockDraft block:
                    Record(block.Block.Index, block.IsOriginal, occurrences, owners);
                    break;
                case StructuredSwitchDraft table:
                    Record(table.Head.Index, table.IsOriginal, occurrences, owners);
                    foreach (var block in table.Chain)
                    {
                        Record(block.Index, table.IsOriginal, occurrences, owners);
                    }
                    break;
                case StructuredExceptionRegionDraft exception:
                    VisitGroup(exception.Group);
                    break;
            }
        }

        protected override void Enter(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredIfDraft conditional:
                    Record(conditional.ConditionBlock.Index, conditional.IsOriginal, occurrences, owners);
                    break;
                case StructuredLoopDraft { ConditionBlock: { } condition } loop:
                    Record(condition.Index, loop.IsOriginal, occurrences, owners);
                    break;
                case StructuredDispatcherDraft dispatcher:
                    foreach (var block in dispatcher.Blocks)
                    {
                        Record(block.Block.Index, block.IsOriginal, occurrences, owners);
                    }
                    break;
            }
        }

        protected override void EnterBody(StructuredRegionDraft region, int index)
        {
            if (region is StructuredPostTestLoopDraft loop && index == 1)
            {
                Record(loop.ConditionBlock.Index, loop.IsOriginal, occurrences, owners);
            }
        }

        private void VisitGroup(StructuredExceptionGroupDraft group)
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
                        Schedule(() => VisitGroup(nested.Group));
                        break;
                    default:
                        throw new InvalidOperationException(
                            $"Unsupported structured exception part '{part.GetType().Name}'.");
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
    }

    private static void Record(
        int block,
        bool ownsBody,
        Dictionary<int, int> occurrences,
        Dictionary<int, int> owners)
    {
        occurrences[block] = occurrences.GetValueOrDefault(block) + 1;
        if (ownsBody)
        {
            owners[block] = owners.GetValueOrDefault(block) + 1;
        }
    }
}
