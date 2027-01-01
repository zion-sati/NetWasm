// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Whether the code places its protected blocks more than twice each on average, those placed in the code of another's
// continuations counted wherever that one stands. A copy of a few is what the layout in place costs.
internal sealed class RepeatedProtectedBlockClassifier : IRepeatedProtectedBlockClassifier
{
    public bool Classify(StructuredMethodLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var placements = new Placements();
        return placements.Count(layout.Body) > 2.0 * placements.ProtectedBlocks;
    }

    // A group's code and its continuations' are counted once per form of its region: the continuation that follows the region
    // and those that go through a dispatcher have no code with it. The count of a long row is past any integer's range.
    // The walk nests as deep as the row is long, so it is on a heap stack.
    private sealed class Placements
    {
        private readonly HeapRecursion<double> _calls = new();
        private readonly Dictionary<(StructuredExceptionGroupDraft, int?, bool), double> _forms = [];

        internal int ProtectedBlocks => _forms.Keys.Select(form => (form.Item1.TryOffset, form.Item1.TryLength)).Distinct().Count();

        internal double Count(StructuredSequenceDraft body) => _calls.Run(Sequences([body]));

        private IEnumerable<HeapCall<double>> Sequences(IEnumerable<StructuredSequenceDraft> sequences)
        {
            var regions = new ExceptionRegions();
            foreach (var sequence in sequences) regions.Visit(sequence);
            var count = 0.0;
            foreach (var region in regions.Found)
            {
                yield return HeapCall.Call(Region(region));
                count += _calls.Result;
            }

            yield return HeapCall.Return(count);
        }

        private IEnumerable<HeapCall<double>> Region(StructuredExceptionRegionDraft region)
        {
            var group = region.Group;
            var form = (group, region.FallthroughContinuationIndex, region.DispatcherContinuations.IsEmpty);
            if (!_forms.TryGetValue(form, out var count))
            {
                var nested = group.ProtectedParts.OfType<StructuredNestedExceptionGroupDraft>()
                    .Select(StructuredRegionDraft (part) => new StructuredExceptionRegionDraft(part.Group, null));
                yield return HeapCall.Call(Sequences(
                [
                    new([.. nested]),
                    .. group.ProtectedParts.OfType<StructuredExceptionCodeDraft>().Select(part => part.Body),
                    .. group.Clauses.Select(clause => clause.HandlerBody),
                    .. group.Clauses.Select(clause => clause.FilterBody).OfType<StructuredSequenceDraft>(),
                    .. group.NormalContinuations
                        .Where((_, index) => index != region.FallthroughContinuationIndex && !region.DispatcherContinuations.Contains(index))
                        .Select(continuation => continuation.Body),
                    new(group.ContinuationDispatcher is { } dispatcher ? [dispatcher] : []),
                ]));
                _forms[form] = count = 1 + _calls.Result;
            }

            yield return HeapCall.Return(count);
        }
    }

    private sealed class ExceptionRegions : StructuredSequenceDraftVisitor
    {
        internal List<StructuredExceptionRegionDraft> Found { get; } = [];

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            if (region is StructuredExceptionRegionDraft exception) Found.Add(exception);
        }
    }
}
