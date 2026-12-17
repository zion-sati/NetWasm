// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredBlockOwnershipValidator : IStructuredBlockOwnershipValidator
{
    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var owners = new Dictionary<StructuredBlockId, int>();
        new Census(method, owners).Walk(method.Body, default);
        var invalid = method.Blocks.Keys
            .Where(block => owners.GetValueOrDefault(block) != 1)
            .ToArray();
        if (invalid.Length != 0)
        {
            throw new InvalidOperationException(
                $"Structured blocks require exactly one owner; invalid count: {invalid.Length}.");
        }
    }

    // Each owning occurrence, counted without recursion: the walk schedules an exception group's code where its first
    // region is.
    private sealed class Census(StructuredMethod method, Dictionary<StructuredBlockId, int> owners) :
        StructuredOccurrenceWalker<ValueTuple>
    {
        private readonly HashSet<StructuredExceptionGroupId> _visitedGroups = [];

        protected override void VisitOccurrence(StructuredBlockOccurrence occurrence, ValueTuple context) =>
            Record(occurrence, owners);

        protected override void VisitExceptionRegion(StructuredExceptionRegion region, ValueTuple context) =>
            VisitGroup(region.Group);

        private void VisitGroup(StructuredExceptionGroupId groupId)
        {
            if (!_visitedGroups.Add(groupId) || !method.ExceptionGroups.TryGetValue(groupId, out var group)) return;
            foreach (var part in group.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredExceptionCode code:
                        Schedule(code.Body, default);
                        break;
                    case StructuredNestedExceptionGroup nested:
                        Schedule(() => VisitGroup(nested.Group));
                        break;
                }
            }
            foreach (var clause in group.Clauses)
            {
                if (clause.FilterBody is not null) Schedule(clause.FilterBody, default);
                Schedule(clause.HandlerBody, default);
            }
            foreach (var continuation in group.NormalContinuations)
                Schedule(continuation.Body, default);
            if (group.ContinuationDispatcher is not null)
                Schedule(new StructuredSequence([group.ContinuationDispatcher]), default);
        }
    }

    private static void Record(
        StructuredBlockOccurrence occurrence,
        Dictionary<StructuredBlockId, int> owners)
    {
        if (occurrence.Role == StructuredBlockRole.Owner)
            owners[occurrence.Block] = owners.GetValueOrDefault(occurrence.Block) + 1;
    }
}
