// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Draft;

internal sealed class ExceptionGroupCollector : IExceptionGroupCollector
{
    public ImmutableArray<StructuredExceptionGroupDraft> Collect(StructuredMethodDraft method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var search = new GroupSearch();
        foreach (var exceptionGroup in method.ExceptionGroups)
        {
            search.Add(exceptionGroup);
        }

        search.Visit(method.Body);
        return search.Groups.ToImmutable();
    }

    // Each group once, in the order a walk of its code meets it: a group's protected parts, its handlers and filters,
    // its continuations and its continuation dispatcher, with the groups their code holds, without recursion.
    private sealed class GroupSearch : StructuredSequenceDraftVisitor
    {
        private readonly HashSet<StructuredExceptionGroupDraft> _seen = new(ReferenceEqualityComparer.Instance);

        public ImmutableArray<StructuredExceptionGroupDraft>.Builder Groups { get; } =
            ImmutableArray.CreateBuilder<StructuredExceptionGroupDraft>();

        internal void Add(StructuredExceptionGroupDraft exceptionGroup) => Run(() => AddGroup(exceptionGroup));

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            if (region is StructuredExceptionRegionDraft exception)
            {
                AddGroup(exception.Group);
            }
        }

        private void AddGroup(StructuredExceptionGroupDraft exceptionGroup)
        {
            if (!_seen.Add(exceptionGroup))
            {
                return;
            }

            Groups.Add(exceptionGroup);
            foreach (var part in exceptionGroup.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredExceptionCodeDraft code:
                        Schedule(code.Body);
                        break;
                    case StructuredNestedExceptionGroupDraft nested:
                        Schedule(() => AddGroup(nested.Group));
                        break;
                }
            }

            foreach (var clause in exceptionGroup.Clauses)
            {
                Schedule(clause.HandlerBody);
                if (clause.FilterBody is not null)
                {
                    Schedule(clause.FilterBody);
                }
            }

            foreach (var continuation in exceptionGroup.NormalContinuations)
            {
                Schedule(continuation.Body);
            }

            if (exceptionGroup.ContinuationDispatcher is not null)
            {
                Schedule(new StructuredSequenceDraft([exceptionGroup.ContinuationDispatcher]));
            }
        }
    }
}
