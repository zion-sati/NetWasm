// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// A loop region of a method's structure (a StructuredLoop, StructuredPostTestLoop or StructuredLabeledLoop), the blocks
// that occur inside it (an exit body's are after it), and the loops it lies in, outermost first. Exclusive: none of its
// blocks also occurs outside it, so code before the loop runs before any of them.
internal sealed record StructuredLoopRegion(
    StructuredRegion Region,
    ImmutableHashSet<StructuredBlockId> Blocks,
    ImmutableArray<StructuredRegion> Enclosing,
    bool Exclusive);

// The loop regions of a method in the order emission meets them (a loop before those inside it). The walk follows
// emission: an exception region's protected code, handlers, filters, continuations and continuation dispatcher stand
// where the region does, so a loop's blocks include those of the protected blocks inside it.
internal static class StructuredLoopRegions
{
    public static ImmutableArray<StructuredLoopRegion> Collect(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var walk = new Walk(method);
        walk.Walk(method.Body, default);
        // A group no region names is walked outside every loop, which only makes loops less exclusive.
        foreach (var group in method.TopLevelExceptionGroups) walk.Run(group);
        return [.. walk.Loops.Select(loop => new StructuredLoopRegion(
            loop.Region,
            [.. loop.Blocks.Keys],
            loop.Enclosing,
            loop.Blocks.All(pair => walk.Occurrences[pair.Key] == pair.Value)))];
    }

    // The walk holds the structured code's nesting in a heap stack: a loop is open from its entry to its exit body
    // (a labeled loop to its end), and an exception group's code is scheduled where its region is.
    private sealed class Walk(StructuredMethod method) : StructuredOccurrenceWalker<ValueTuple>
    {
        private readonly List<int> _open = [];
        private readonly HashSet<StructuredExceptionGroupId> _groups = [];

        public List<(StructuredRegion Region, Dictionary<StructuredBlockId, int> Blocks, ImmutableArray<StructuredRegion> Enclosing)> Loops { get; } = [];

        public Dictionary<StructuredBlockId, int> Occurrences { get; } = [];

        internal void Run(StructuredExceptionGroupId id) => Run(() => Group(id));

        protected override bool Descends(StructuredRegion region) =>
            region is StructuredSequence || base.Descends(region);

        protected override void VisitOccurrence(StructuredBlockOccurrence occurrence, ValueTuple context) =>
            Add(occurrence);

        protected override void VisitExceptionRegion(StructuredExceptionRegion region, ValueTuple context) =>
            Group(region.Group);

        // A loop opens before its condition, which is part of it.
        protected override void Enter(StructuredRegion region, ValueTuple context)
        {
            if (region is StructuredLoop or StructuredPostTestLoop or StructuredLabeledLoop)
            {
                _open.Add(Loops.Count);
                Loops.Add((region, [], [.. _open.SkipLast(1).Select(index => Loops[index].Region)]));
            }
            base.Enter(region, context);
        }

        // A loop's exit body follows it.
        protected override ValueTuple EnterBody(StructuredRegion region, int index, ValueTuple context)
        {
            context = base.EnterBody(region, index, context);
            if (region is StructuredLoop or StructuredPostTestLoop && index == 2)
            {
                _open.RemoveAt(_open.Count - 1);
            }
            return context;
        }

        protected override void Leave(StructuredRegion region, ValueTuple context)
        {
            if (region is StructuredLabeledLoop)
            {
                _open.RemoveAt(_open.Count - 1);
            }
        }

        private void Group(StructuredExceptionGroupId id)
        {
            if (!_groups.Add(id)) return;
            if (!method.ExceptionGroups.TryGetValue(id, out var group))
            {
                throw new InvalidOperationException($"structured exception group '{id.Value}' is not defined");
            }
            foreach (var part in group.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredNestedExceptionGroup nested:
                        Schedule(() => Group(nested.Group));
                        break;
                    case StructuredExceptionCode code:
                        Schedule(code.Body, default);
                        break;
                }
            }
            foreach (var clause in group.Clauses)
            {
                Schedule(clause.HandlerBody, default);
                if (clause.FilterBody is { } filter) Schedule(filter, default);
            }
            foreach (var continuation in group.NormalContinuations) Schedule(continuation.Body, default);
            if (group.ContinuationDispatcher is { } dispatcher) Schedule(new StructuredSequence([dispatcher]), default);
        }

        private void Add(StructuredBlockOccurrence occurrence)
        {
            Occurrences[occurrence.Block] = Occurrences.GetValueOrDefault(occurrence.Block) + 1;
            foreach (var index in _open)
            {
                var blocks = Loops[index].Blocks;
                blocks[occurrence.Block] = blocks.GetValueOrDefault(occurrence.Block) + 1;
            }
        }
    }
}
