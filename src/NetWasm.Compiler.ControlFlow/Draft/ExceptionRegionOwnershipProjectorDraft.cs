// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Draft;

internal sealed class ExceptionRegionOwnershipProjectorDraft(
    IExceptionGroupCollector exceptionGroups,
    IExceptionGroupParentMapBuilder exceptionGroupParents) :
    IExceptionRegionOwnershipProjectorDraft
{
    public StructuredMethodDraft Project(StructuredMethodDraft method)
    {
        ArgumentNullException.ThrowIfNull(method);

        var parents = exceptionGroupParents.Build(exceptionGroups.Collect(method));
        var projectedGroups = new Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft>(
            ReferenceEqualityComparer.Instance);

        return method with
        {
            Body = ProjectSequence(method.Body, null),
            ExceptionGroups = [.. method.ExceptionGroups.Select(ProjectGroup)],
            BodyParts = [.. method.BodyParts.Select(part => ProjectPart(part, null))]
        };

        // A group's projection holds the projections of the groups it places, as deep as protected regions nest, so the
        // groups it places are projected first, on a heap stack: the browser compiler runs on the engine's stack.
        StructuredExceptionGroupDraft ProjectGroup(StructuredExceptionGroupDraft group)
        {
            if (projectedGroups.TryGetValue(group, out var projected))
            {
                return projected;
            }

            var pending = new Stack<(StructuredExceptionGroupDraft Group, bool PlacedProjected)>();
            pending.Push((group, false));
            while (pending.TryPop(out var next))
            {
                if (projectedGroups.ContainsKey(next.Group))
                {
                    continue;
                }
                if (next.PlacedProjected)
                {
                    projectedGroups.Add(next.Group, ProjectPlaced(next.Group));
                    continue;
                }
                pending.Push((next.Group, true));
                foreach (var placed in PlacedGroups(next.Group, parents))
                {
                    if (!projectedGroups.ContainsKey(placed))
                    {
                        pending.Push((placed, false));
                    }
                }
            }
            return projectedGroups[group];
        }

        // The group once the groups it places are projected.
        StructuredExceptionGroupDraft ProjectPlaced(StructuredExceptionGroupDraft group) =>
            group with
            {
                ProtectedParts = [.. group.ProtectedParts.Select(part => ProjectPart(part, group))],
                Clauses =
                [
                    .. group.Clauses.Select(clause => clause with
                    {
                        HandlerBody = ProjectSequence(clause.HandlerBody, group),
                        FilterBody = clause.FilterBody is null
                            ? null
                            : ProjectSequence(clause.FilterBody, group)
                    })
                ],
                NormalContinuations =
                [
                    .. group.NormalContinuations.Select(continuation => continuation with
                    {
                        Body = ProjectSequence(
                            continuation.Body,
                            parents.GetValueOrDefault(group))
                    })
                ],
                ContinuationDispatcher = ProjectDispatcher(
                    group.ContinuationDispatcher,
                    parents.GetValueOrDefault(group))
            };

        StructuredExceptionPartDraft ProjectPart(
            StructuredExceptionPartDraft part,
            StructuredExceptionGroupDraft? activeGroup) =>
            part switch
            {
                StructuredExceptionCodeDraft code => code with
                {
                    Body = ProjectSequence(code.Body, activeGroup)
                },
                StructuredNestedExceptionGroupDraft nested => nested with
                {
                    Group = ProjectGroup(nested.Group)
                },
                _ => part
            };

        StructuredSequenceDraft ProjectSequence(
            StructuredSequenceDraft sequence,
            StructuredExceptionGroupDraft? activeGroup) =>
            new SequenceProjection(activeGroup, parents, ProjectGroup).Rebuild(sequence);

        StructuredDispatcherDraft? ProjectDispatcher(
            StructuredDispatcherDraft? dispatcher,
            StructuredExceptionGroupDraft? activeGroup) =>
            dispatcher is null
                ? null
                : dispatcher with
                {
                    Exits =
                    [
                        .. dispatcher.Exits.Select(exit => exit with
                        {
                            Body = ProjectSequence(exit.Body, activeGroup)
                        })
                    ]
                };
    }

    // The groups the group's projection places, as ProjectPlaced and SequenceProjection reach them: its nested groups,
    // and the exception regions that stay in its protected code, handlers and filters under it, and in its
    // continuations and continuation dispatcher under its parent.
    private static List<StructuredExceptionGroupDraft> PlacedGroups(
        StructuredExceptionGroupDraft group,
        IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> parents)
    {
        var placed = new List<StructuredExceptionGroupDraft>();
        var inGroup = new PlacedGroupSearch(group, parents, placed);
        foreach (var part in group.ProtectedParts)
        {
            switch (part)
            {
                case StructuredExceptionCodeDraft code:
                    inGroup.Visit(code.Body);
                    break;
                case StructuredNestedExceptionGroupDraft nested:
                    placed.Add(nested.Group);
                    break;
            }
        }
        foreach (var clause in group.Clauses)
        {
            inGroup.Visit(clause.HandlerBody);
            if (clause.FilterBody is { } filter)
            {
                inGroup.Visit(filter);
            }
        }
        var inParent = new PlacedGroupSearch(parents.GetValueOrDefault(group), parents, placed);
        foreach (var continuation in group.NormalContinuations)
        {
            inParent.Visit(continuation.Body);
        }
        foreach (var exit in group.ContinuationDispatcher?.Exits ?? [])
        {
            inParent.Visit(exit.Body);
        }
        return placed;
    }

    private sealed class PlacedGroupSearch(
        StructuredExceptionGroupDraft? activeGroup,
        IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> parents,
        List<StructuredExceptionGroupDraft> placed) : StructuredSequenceDraftVisitor
    {
        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            if (region is StructuredExceptionRegionDraft exception &&
                IsFormOf(parents.GetValueOrDefault(exception.Group), activeGroup))
            {
                placed.Add(exception.Group);
            }
        }
    }

    // One sequence's code under its active group, rebuilt without recursion: an exception region stays where its group's
    // parent is the active group, in any of the parent's forms, with its group projected; every other region keeps its
    // place, and a region's bodies are projected under the same group.
    private sealed class SequenceProjection(
        StructuredExceptionGroupDraft? activeGroup,
        IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> parents,
        Func<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft> projectGroup) :
        StructuredSequenceDraftRebuilder<StructuredRegionDraft, StructuredSequenceDraft, ValueTuple>
    {
        protected override StructuredRegionDraft? RebuildLeaf(StructuredRegionDraft region) => region switch
        {
            StructuredExceptionRegionDraft exception
                when IsFormOf(parents.GetValueOrDefault(exception.Group), activeGroup) =>
                exception with { Group = projectGroup(exception.Group) },
            StructuredExceptionRegionDraft => null,
            _ => region,
        };

        protected override StructuredRegionDraft RebuildRegion(
            StructuredRegionDraft region,
            StructuredSequenceDraft[] bodies,
            ValueTuple state) => StructuredDraftBodies.With(region, bodies);

        protected override StructuredSequenceDraft CreateSequence(
            ImmutableArray<StructuredRegionDraft> regions,
            StructuredSequenceDraft original) => original with { Regions = regions };
    }

    // A region belongs to the code of its parent group, in each form the group is laid out in: the forms of one group
    // share its try range (ExceptionGroupParentMapBuilder).
    private static bool IsFormOf(StructuredExceptionGroupDraft? parent, StructuredExceptionGroupDraft? activeGroup) =>
        ReferenceEquals(parent, activeGroup) ||
        (parent is not null && activeGroup is not null &&
         (parent.TryOffset, parent.TryLength) == (activeGroup.TryOffset, activeGroup.TryLength));
}
