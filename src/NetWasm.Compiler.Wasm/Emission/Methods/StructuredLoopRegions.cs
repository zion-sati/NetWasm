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
        walk.Sequence(method.Body);
        // A group no region names is walked outside every loop, which only makes loops less exclusive.
        foreach (var group in method.TopLevelExceptionGroups) walk.Group(group);
        return [.. walk.Loops.Select(loop => new StructuredLoopRegion(
            loop.Region,
            [.. loop.Blocks.Keys],
            loop.Enclosing,
            loop.Blocks.All(pair => walk.Occurrences[pair.Key] == pair.Value)))];
    }

    private sealed class Walk(StructuredMethod method)
    {
        private readonly List<int> _open = [];
        private readonly HashSet<StructuredExceptionGroupId> _groups = [];

        public List<(StructuredRegion Region, Dictionary<StructuredBlockId, int> Blocks, ImmutableArray<StructuredRegion> Enclosing)> Loops { get; } = [];

        public Dictionary<StructuredBlockId, int> Occurrences { get; } = [];

        internal void Sequence(StructuredSequence sequence)
        {
            foreach (var region in sequence.Regions) Region(region);
        }

        internal void Group(StructuredExceptionGroupId id)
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
                        Group(nested.Group);
                        break;
                    case StructuredExceptionCode code:
                        Sequence(code.Body);
                        break;
                }
            }
            foreach (var clause in group.Clauses)
            {
                Sequence(clause.HandlerBody);
                if (clause.FilterBody is { } filter) Sequence(filter);
            }
            foreach (var continuation in group.NormalContinuations) Sequence(continuation.Body);
            if (group.ContinuationDispatcher is { } dispatcher) Region(dispatcher);
        }

        private void Region(StructuredRegion region)
        {
            switch (region)
            {
                case StructuredSequence sequence:
                    Sequence(sequence);
                    break;
                case StructuredCode code:
                    Add(code.Occurrence);
                    break;
                case StructuredSwitch table:
                    Add(table.Head);
                    foreach (var block in table.Chain) Add(block);
                    break;
                case StructuredIf conditional:
                    Add(conditional.Condition);
                    Sequence(conditional.WhenTrue);
                    Sequence(conditional.WhenFalse);
                    break;
                case StructuredLoop loop:
                    Loop(loop, () =>
                    {
                        if (loop.Condition is { } condition) Add(condition);
                        Sequence(loop.Body);
                        Sequence(loop.ContinueBody);
                    });
                    Sequence(loop.ExitBody);
                    break;
                case StructuredPostTestLoop loop:
                    Loop(loop, () =>
                    {
                        Sequence(loop.Body);
                        Add(loop.Condition);
                        Sequence(loop.ContinueBody);
                    });
                    Sequence(loop.ExitBody);
                    break;
                case StructuredLabeledBlock labeled:
                    Sequence(labeled.Body);
                    break;
                case StructuredLabeledLoop labeled:
                    Loop(labeled, () => Sequence(labeled.Body));
                    break;
                case StructuredDispatcher dispatcher:
                    foreach (var block in dispatcher.Blocks) Add(block.Occurrence);
                    foreach (var exit in dispatcher.Exits) Sequence(exit.Body);
                    break;
                case StructuredExceptionRegion exception:
                    Group(exception.Group);
                    break;
            }
        }

        private void Loop(StructuredRegion region, Action body)
        {
            _open.Add(Loops.Count);
            Loops.Add((region, [], [.. _open.SkipLast(1).Select(index => Loops[index].Region)]));
            body();
            _open.RemoveAt(_open.Count - 1);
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
