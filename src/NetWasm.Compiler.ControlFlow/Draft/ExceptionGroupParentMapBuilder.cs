// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Draft;

// A group's parent is the group whose try, filter or handler immediately holds it. Structuring can lay out one IL group in
// more than one form (as built, and without its own continuation dispatcher where an enclosing one holds its
// continuations), copies that share its try range, which names one group in a method (a method's exception regions are
// grouped by try range); the forms are one parent, the first one listed, and their nested groups are each form's.
internal sealed class ExceptionGroupParentMapBuilder(IExceptionScopeFinder exceptionScopes) :
    IExceptionGroupParentMapBuilder
{
    public IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> Build(
        ImmutableArray<StructuredExceptionGroupDraft> exceptionGroups)
    {
        var sources = new Dictionary<StructuredExceptionGroupDraft, ExceptionGroupSource>(
            ReferenceEqualityComparer.Instance);
        foreach (var exceptionGroup in exceptionGroups)
        {
            sources.Add(
                exceptionGroup,
                new ExceptionGroupSource(
                    exceptionGroup.TryOffset,
                    exceptionGroup.TryLength,
                    [.. exceptionGroup.Clauses.Select(clause => clause.Region)]));
        }

        var forms = new Dictionary<(int TryOffset, int TryLength), StructuredExceptionGroupDraft>();
        foreach (var exceptionGroup in exceptionGroups) forms.TryAdd(Lexical(exceptionGroup), exceptionGroup);

        return Nested(exceptionGroups, sources, forms) ?? Searched(exceptionGroups, sources, forms);
    }

    // Each group's parent from one sort and one stack sweep over the groups' ranges, when they nest as ECMA-335 II.19
    // has a method's protected regions nest: a group's span (its try through its last handler) holds its own try,
    // filters and handlers directly, and a span inside another group's lies within one of that group's tries, filters
    // or handlers, which holds it immediately and is its parent's. The ranges a position lies in are then a chain, the
    // stack, so each span's parent is the scope under it, with no search over every group around it. Null when the
    // ranges nest any other way (a handler or filter before its try, code of another group between a try and its
    // handlers, invalid IL): the search answers those, and keeps rejecting a group with two immediate parents.
    private static Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?>? Nested(
        ImmutableArray<StructuredExceptionGroupDraft> exceptionGroups,
        Dictionary<StructuredExceptionGroupDraft, ExceptionGroupSource> sources,
        Dictionary<(int TryOffset, int TryLength), StructuredExceptionGroupDraft> forms)
    {
        // A group's forms share its ranges, so each range is taken once, from the form listed first; forms whose clauses
        // differ go to the search, which tests each form's own.
        var lexical = exceptionGroups.Where(group => ReferenceEquals(forms[Lexical(group)], group)).ToArray();
        foreach (var exceptionGroup in exceptionGroups)
        {
            if (!Ranges(sources[exceptionGroup]).SequenceEqual(Ranges(sources[forms[Lexical(exceptionGroup)]])))
                return null;
        }
        var ranges = new List<(int Start, int End, bool Span, int Group)>();
        for (var group = 0; group < lexical.Length; group++)
        {
            var source = sources[lexical[group]];
            ranges.Add((source.TryOffset, source.Extent, true, group));
            ranges.Add((source.TryOffset, source.TryEnd, false, group));
            foreach (var region in source.Regions)
            {
                if (region.FilterOffset is int filter)
                {
                    if (filter < source.TryEnd) return null;
                    ranges.Add((filter, region.HandlerOffset, false, group));
                }
                if (region.HandlerOffset < source.TryEnd) return null;
                ranges.Add((region.HandlerOffset, checked(region.HandlerOffset + region.HandlerLength), false, group));
            }
        }
        // Outer first: by start, then the longer range, then a try, filter or handler ahead of a span it equals, which
        // it holds.
        ranges.Sort((left, right) =>
            left.Start != right.Start ? left.Start.CompareTo(right.Start)
            : left.End != right.End ? right.End.CompareTo(left.End)
            : left.Span != right.Span ? left.Span.CompareTo(right.Span)
            : left.Group.CompareTo(right.Group));
        var parents = new int[lexical.Length];
        // The method's code holds every range, as a scope of no group: a span directly inside it has no parent.
        var open = new Stack<(int End, bool Span, int Group)>();
        open.Push((int.MaxValue, false, -1));
        foreach (var range in ranges)
        {
            while (open.Peek().End <= range.Start) open.Pop();
            var holder = open.Peek();
            if (holder.End < range.End) return null;
            if (range.Span)
            {
                // A span directly inside another span lies between that group's try and handlers.
                if (holder.Span) return null;
                parents[range.Group] = holder.Group;
            }
            // A try, filter or handler lies directly inside its own group's span, not inside another of its scopes.
            else if (!holder.Span || holder.Group != range.Group)
            {
                return null;
            }
            open.Push((range.End, range.Span, range.Group));
        }

        var index = new Dictionary<(int TryOffset, int TryLength), int>();
        for (var group = 0; group < lexical.Length; group++) index.Add(Lexical(lexical[group]), group);
        var result = new Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?>(
            ReferenceEqualityComparer.Instance);
        foreach (var exceptionGroup in exceptionGroups)
        {
            var parent = parents[index[Lexical(exceptionGroup)]];
            result.Add(exceptionGroup, parent < 0 ? null : lexical[parent]);
        }
        return result;
    }

    private static IEnumerable<(int? Filter, int Handler, int Length)> Ranges(ExceptionGroupSource source) =>
        source.Regions.Select(region => (region.FilterOffset, region.HandlerOffset, region.HandlerLength));

    // Each group's parent by testing every group open around it: for methods whose ranges Nested does not answer.
    private Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> Searched(
        ImmutableArray<StructuredExceptionGroupDraft> exceptionGroups,
        Dictionary<StructuredExceptionGroupDraft, ExceptionGroupSource> sources,
        Dictionary<(int TryOffset, int TryLength), StructuredExceptionGroupDraft> forms)
    {
        var parents = new Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?>(
            ReferenceEqualityComparer.Instance);
        var containersOf = Containers(exceptionGroups, sources);
        foreach (var candidate in exceptionGroups)
        {
            var containers = containersOf[candidate]
                .Where(container => exceptionScopes.Find(sources[container], sources[candidate]) is not null)
                .ToImmutableArray();
            var immediate = containers
                .Where(container =>
                    !containers.Any(other =>
                        !ReferenceEquals(other, container) &&
                        exceptionScopes.Find(sources[container], sources[other]) is not null))
                .Select(container => forms[Lexical(container)])
                .Distinct(ReferenceEqualityComparer.Instance)
                .Cast<StructuredExceptionGroupDraft>()
                .ToImmutableArray();

            if (immediate.Length > 1)
            {
                throw new InvalidOperationException(
                    "An exception group has more than one immediate lexical parent.");
            }

            parents.Add(candidate, immediate.Length == 0 ? null : immediate[0]);
        }

        return parents;
    }

    private static (int TryOffset, int TryLength) Lexical(StructuredExceptionGroupDraft group) =>
        (group.TryOffset, group.TryLength);

    // For each group, the other groups with a scope (try, filter, handler) open where it starts and reaching past its
    // extent: its possible containers, found by one sweep over the groups in try order with the scopes open there, as
    // many as the nesting is deep, rather than every group per group. Find confirms each.
    private static Dictionary<StructuredExceptionGroupDraft, List<StructuredExceptionGroupDraft>> Containers(
        ImmutableArray<StructuredExceptionGroupDraft> groups,
        Dictionary<StructuredExceptionGroupDraft, ExceptionGroupSource> sources)
    {
        var scopes = new List<(int Start, int End, int Owner)>();
        for (var owner = 0; owner < groups.Length; owner++)
        {
            var source = sources[groups[owner]];
            scopes.Add((source.TryOffset, source.TryEnd, owner));
            foreach (var region in source.Regions)
            {
                if (region.FilterOffset is int filter) scopes.Add((filter, region.HandlerOffset, owner));
                scopes.Add((region.HandlerOffset, checked(region.HandlerOffset + region.HandlerLength), owner));
            }
        }
        var byStart = scopes.OrderBy(scope => scope.Start).ToArray();
        var containers = new Dictionary<StructuredExceptionGroupDraft, List<StructuredExceptionGroupDraft>>(
            ReferenceEqualityComparer.Instance);
        var open = new List<(int Start, int End, int Owner)>();
        var next = 0;
        foreach (var candidate in Enumerable.Range(0, groups.Length).OrderBy(index => sources[groups[index]].TryOffset))
        {
            var source = sources[groups[candidate]];
            while (next < byStart.Length && byStart[next].Start <= source.TryOffset) open.Add(byStart[next++]);
            open.RemoveAll(scope => scope.End < source.TryOffset);
            var extent = source.Extent;
            containers[groups[candidate]] =
            [
                .. open.Where(scope => scope.Owner != candidate && scope.End >= extent)
                    .Select(scope => scope.Owner)
                    .Distinct()
                    .Order()
                    .Select(owner => groups[owner]),
            ];
        }
        return containers;
    }
}
