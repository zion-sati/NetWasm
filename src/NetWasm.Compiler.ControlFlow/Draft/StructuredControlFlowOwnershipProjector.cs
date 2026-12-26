// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Draft;

internal sealed class StructuredControlFlowOwnershipProjector : IStructuredControlFlowOwnershipProjector
{
    public StructuredMethodDraft Project(
        StructuredMethodDraft method,
        ImmutableDictionary<int, int> selectedOwners)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(selectedOwners);
        return new Projection(selectedOwners).Project(method);
    }

    private sealed class Projection(ImmutableDictionary<int, int> selectedOwners)
    {
        private readonly Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft> _groups =
            new(ReferenceEqualityComparer.Instance);
        private int _ordinal;

        // A group's code holds groups as deep as protected regions nest, and is projected where its region is first
        // reached, in the order the occurrences were recorded: the projection runs on a heap stack, as the browser
        // compiler runs on the engine's stack.
        private readonly HeapRecursion<object?> _calls = new();

        internal StructuredMethodDraft Project(StructuredMethodDraft method) => method with
        {
            Body = Project(method.Body),
            ExceptionGroups = [.. method.ExceptionGroups.Select(Project)]
        };

        private StructuredSequenceDraft Project(StructuredSequenceDraft sequence) =>
            (StructuredSequenceDraft)_calls.Run(Projecting(sequence))!;

        private StructuredExceptionGroupDraft Project(StructuredExceptionGroupDraft group) =>
            (StructuredExceptionGroupDraft)_calls.Run(Projecting(group))!;

        // Returns the StructuredSequenceDraft.
        private IEnumerable<HeapCall<object?>> Projecting(StructuredSequenceDraft sequence) =>
            new Ownership(this).RebuildCalls(sequence);

        // Returns the StructuredExceptionGroupDraft: its parts, each clause's filter then handler, its continuations
        // and its continuation dispatcher, in that order.
        private IEnumerable<HeapCall<object?>> Projecting(StructuredExceptionGroupDraft group)
        {
            if (_groups.TryGetValue(group, out var projected))
            {
                yield return HeapCall.Return<object?>(projected);
                yield break;
            }

            var parts = ImmutableArray.CreateBuilder<StructuredExceptionPartDraft>(group.ProtectedParts.Length);
            foreach (var part in group.ProtectedParts)
            {
                switch (part)
                {
                    case StructuredExceptionCodeDraft code:
                        yield return HeapCall.Call(Projecting(code.Body));
                        parts.Add(code with { Body = (StructuredSequenceDraft)_calls.Result! });
                        break;
                    case StructuredNestedExceptionGroupDraft nested:
                        yield return HeapCall.Call(Projecting(nested.Group));
                        parts.Add(nested with { Group = (StructuredExceptionGroupDraft)_calls.Result! });
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown exception part {part.GetType().Name}.");
                }
            }
            var clauses = ImmutableArray.CreateBuilder<StructuredExceptionClauseDraft>(group.Clauses.Length);
            foreach (var clause in group.Clauses)
            {
                StructuredSequenceDraft? filterBody = null;
                if (clause.FilterBody is { } filter)
                {
                    yield return HeapCall.Call(Projecting(filter));
                    filterBody = (StructuredSequenceDraft)_calls.Result!;
                }
                yield return HeapCall.Call(Projecting(clause.HandlerBody));
                clauses.Add(clause with
                {
                    FilterBody = filterBody,
                    HandlerBody = (StructuredSequenceDraft)_calls.Result!,
                });
            }
            var continuations = ImmutableArray.CreateBuilder<StructuredExceptionContinuationDraft>(
                group.NormalContinuations.Length);
            foreach (var continuation in group.NormalContinuations)
            {
                yield return HeapCall.Call(Projecting(continuation.Body));
                continuations.Add(continuation with { Body = (StructuredSequenceDraft)_calls.Result! });
            }
            StructuredDispatcherDraft? dispatcher = null;
            if (group.ContinuationDispatcher is { } continuationDispatcher)
            {
                yield return HeapCall.Call(Projecting(new StructuredSequenceDraft([continuationDispatcher])));
                dispatcher = (StructuredDispatcherDraft)((StructuredSequenceDraft)_calls.Result!).Regions[0];
            }
            projected = group with
            {
                ProtectedParts = parts.MoveToImmutable(),
                Clauses = clauses.MoveToImmutable(),
                NormalContinuations = continuations.MoveToImmutable(),
                ContinuationDispatcher = dispatcher,
            };
            _groups.Add(group, projected);
            yield return HeapCall.Return<object?>(projected);
        }

        // A sequence's regions with their occurrences' ownership, rebuilt without recursion in the order the occurrence
        // collector recorded them: a conditional's or loop's condition before its bodies, a post-test loop's after its
        // body, a dispatcher's blocks before its exits.
        private sealed class Ownership(Projection projection) :
            StructuredSequenceDraftRebuilder<StructuredRegionDraft, StructuredSequenceDraft, Owned>
        {
            // A region's group is projected where the region is first reached.
            protected override IEnumerable<HeapCall<object?>>? BeforeLeaf(StructuredRegionDraft region) =>
                region is StructuredExceptionRegionDraft exception ? projection.Projecting(exception.Group) : null;

            protected override StructuredRegionDraft? RebuildLeaf(StructuredRegionDraft region) => region switch
            {
                StructuredBlockDraft block => block with { IsOriginal = projection.Owns(block.Block.Index) },
                StructuredSwitchDraft table => table with { IsOriginal = projection.OwnsAll(table) },
                StructuredExceptionRegionDraft exception => exception with
                {
                    Group = projection._groups[exception.Group],
                },
                _ => region,
            };

            protected override Owned Begin(StructuredRegionDraft region) => region switch
            {
                StructuredIfDraft conditional => new(projection.Owns(conditional.ConditionBlock.Index), default),
                StructuredLoopDraft loop => new(
                    loop.ConditionBlock is not { } condition || projection.Owns(condition.Index),
                    default),
                StructuredDispatcherDraft dispatcher => new(false, [.. dispatcher.Blocks
                    .Select(block => block with { IsOriginal = projection.Owns(block.Block.Index) })]),
                _ => default,
            };

            protected override Owned EnterBody(StructuredRegionDraft region, int index, Owned state) =>
                region is StructuredPostTestLoopDraft loop && index == 1
                    ? new(projection.Owns(loop.ConditionBlock.Index), default)
                    : state;

            protected override StructuredRegionDraft RebuildRegion(
                StructuredRegionDraft region,
                StructuredSequenceDraft[] bodies,
                Owned state) => region switch
                {
                    StructuredIfDraft conditional => conditional with
                    {
                        IsOriginal = state.IsOriginal,
                        WhenTrue = bodies[0],
                        WhenFalse = bodies[1],
                    },
                    StructuredLoopDraft loop => loop with
                    {
                        IsOriginal = state.IsOriginal,
                        Body = bodies[0],
                        ContinueBody = bodies[1],
                        ExitBody = bodies[2],
                    },
                    StructuredPostTestLoopDraft loop => loop with
                    {
                        Body = bodies[0],
                        IsOriginal = state.IsOriginal,
                        ContinueBody = bodies[1],
                        ExitBody = bodies[2],
                    },
                    StructuredDispatcherDraft dispatcher => dispatcher with
                    {
                        Blocks = state.Blocks,
                        Exits = StructuredDraftBodies.WithBodies(dispatcher.Exits, bodies),
                    },
                    _ => StructuredDraftBodies.With(region, bodies),
                };

            protected override StructuredSequenceDraft CreateSequence(
                ImmutableArray<StructuredRegionDraft> regions,
                StructuredSequenceDraft original) => new(regions);
        }

        // Whether a region owns its condition, or a dispatcher's blocks with their ownership.
        private readonly record struct Owned(bool IsOriginal, ImmutableArray<StructuredDispatcherBlockDraft> Blocks);

        // Owners are selected among the blocks the method's body reaches. A block without one is in an exception group
        // the layout lists but its body never reaches.
        private bool Owns(int block) => selectedOwners.TryGetValue(block, out var owner)
            ? owner == _ordinal++
            : throw new StructuredMethodValidationException(new(
                $"Block {block} is in an exception region the method's body does not reach."));

        // The head and each chain block are occurrences of their own, in the order the collector recorded them; the
        // chain's blocks appear nowhere else, so they are owned exactly when the head is.
        private bool OwnsAll(StructuredSwitchDraft table)
        {
            var owned = Owns(table.Head.Index);
            foreach (var block in table.Chain)
            {
                owned &= Owns(block.Index);
            }
            return owned;
        }
    }
}
