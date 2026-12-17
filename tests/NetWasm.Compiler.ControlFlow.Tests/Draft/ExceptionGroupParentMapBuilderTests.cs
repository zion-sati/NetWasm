// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using NwDraft = global::NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Tests.Draft;

public sealed class ExceptionGroupParentMapBuilderTests
{
    [Fact]
    public void BuildReturnsAnEmptyMapForAnEmptyGroupSet()
    {
        NwDraft.IExceptionGroupParentMapBuilder builder = CreateBuilder();

        var result = builder.Build([]);

        Assert.Empty(result);
    }

    [Fact]
    public void BuildAssignsNullToRootAndUnrelatedGroups()
    {
        var root = Group(0, 20, 30, 1);
        var unrelated = Group(50, 10, 60, 1);
        NwDraft.IExceptionGroupParentMapBuilder builder = CreateBuilder();

        var result = builder.Build([root, unrelated]);

        Assert.Equal(2, result.Count);
        Assert.Null(result[root]);
        Assert.Null(result[unrelated]);
    }

    [Fact]
    public void BuildRecognizesProtectedFilterAndHandlerContainment()
    {
        var container = Group(0, 20, 30, 10, filterOffset: 20);
        var protectedChild = Group(1, 1, 2, 1);
        var filterChild = Group(21, 1, 22, 1);
        var handlerChild = Group(31, 1, 32, 1);
        NwDraft.IExceptionGroupParentMapBuilder builder = CreateBuilder();

        var result = builder.Build([container, protectedChild, filterChild, handlerChild]);

        Assert.Same(container, result[protectedChild]);
        Assert.Same(container, result[filterChild]);
        Assert.Same(container, result[handlerChild]);
        Assert.Null(result[container]);
    }

    [Fact]
    public void BuildSelectsTheImmediateParentFromAContainmentChain()
    {
        var outer = Group(0, 100, 200, 1);
        var middle = Group(10, 50, 60, 1);
        var inner = Group(20, 10, 30, 1);
        NwDraft.IExceptionGroupParentMapBuilder builder = CreateBuilder();

        var result = builder.Build([outer, middle, inner]);

        Assert.Null(result[outer]);
        Assert.Same(outer, result[middle]);
        Assert.Same(middle, result[inner]);
    }

    // Structuring can lay out one group in two forms (as built, and without its own continuation dispatcher inside an
    // enclosing one), copies sharing its try range and its nested groups: those have one parent, the form listed
    // first, rather than two.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFormsOfAGroupAreOneParent(bool formFirst)
    {
        var built = Group(0, 20, 30, 10);
        var form = built with { ContinuationJoinBlock = 7 };
        var protectedChild = Group(1, 1, 2, 1);
        var handlerChild = Group(31, 1, 32, 1);
        NwDraft.IExceptionGroupParentMapBuilder builder = CreateBuilder();

        var result = builder.Build(formFirst
            ? [form, built, protectedChild, handlerChild]
            : [built, form, protectedChild, handlerChild]);

        var first = formFirst ? form : built;
        Assert.Same(first, result[protectedChild]);
        Assert.Same(first, result[handlerChild]);
        Assert.Null(result[built]);
        Assert.Null(result[form]);
    }

    [Fact]
    public void BuildRejectsAGroupWithMultipleImmediateParents()
    {
        var firstContainer = Group(0, 1, 10, 10);
        var secondContainer = Group(5, 1, 10, 10);
        var candidate = Group(10, 1, 11, 1);
        NwDraft.IExceptionGroupParentMapBuilder builder = CreateBuilder();

        var exception = Assert.Throws<InvalidOperationException>(
            () => builder.Build([firstContainer, secondContainer, candidate]));

        Assert.Contains("more than one immediate lexical parent", exception.Message);
    }

    // A chain of groups as deep as a method's trys nest (each in the one before's try, sharing its start or not, its
    // handler ending where that try does) takes one sweep: the scope finder that would search is never asked.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeepChainOfGroupsIsSweptWithoutASearch(bool sharedStart)
    {
        const int depth = 5_000;
        var groups = new NwDraft.StructuredExceptionGroupDraft[depth];
        for (var level = 0; level < depth; level++)
        {
            groups[level] = sharedStart
                ? Group(0, 2 * (depth - level), 2 * (depth - level), 1)
                : Group(level, 2 * (depth - level), 2 * depth - level, 1);
        }

        var result = new NwDraft.ExceptionGroupParentMapBuilder(new UnaskedScopeFinder()).Build([.. groups]);

        Assert.Null(result[groups[0]]);
        for (var level = 1; level < depth; level++)
        {
            Assert.Same(groups[level - 1], result[groups[level]]);
        }
    }

    // Generated nestings of groups (in tries, filters and handlers, sharing starts and ends, with a second form of some
    // groups) are swept without a search, to the parents the search over every open group gives them. A group whose
    // handler comes before its try, apart from the rest, sends the same method to the search.
    [Fact]
    public void TheSweepFindsTheParentsTheSearchFinds()
    {
        var random = new Random(20261215);
        var nested = 0;
        for (var method = 0; method < 300; method++)
        {
            var groups = new List<NwDraft.StructuredExceptionGroupDraft>();
            var end = Generate(random, groups, 0, 3);

            var swept = new NwDraft.ExceptionGroupParentMapBuilder(new UnaskedScopeFinder()).Build([.. groups]);
            var searched = CreateBuilder().Build([.. groups, Group(end + 10, 5, end, 5)]);

            Assert.All(groups, group => Assert.Same(searched[group], swept[group]));
            nested += groups.Count(group => swept[group] is not null);
        }
        Assert.True(nested > 300, $"{nested} groups had a parent.");
    }

    // Ranges that do not nest as protected regions do are answered by the search: an outer try ending inside a
    // group's handler, code of another group between a try and its handler, a try that holds part of another group,
    // and a filter or handler before its try.
    [Fact]
    public void RangesThatDoNotNestAreSearched()
    {
        var builder = CreateBuilder();
        var outer = Group(0, 10, 10, 10);
        var straddling = Group(5, 10, 15, 1);
        var overlapping = builder.Build([outer, straddling]);
        Assert.Null(overlapping[outer]);
        Assert.Null(overlapping[straddling]);

        var apart = Group(0, 10, 30, 10);
        var between = Group(15, 5, 20, 5);
        var gap = builder.Build([apart, between]);
        Assert.Null(gap[apart]);
        Assert.Null(gap[between]);

        var split = Group(10, 10, 25, 10);
        var holding = Group(10, 12, 22, 2);
        var candidate = Group(12, 1, 13, 1);
        Assert.Contains("more than one immediate lexical parent", Assert.Throws<InvalidOperationException>(
            () => builder.Build([split, holding, candidate])).Message);

        var container = Group(10, 10, 0, 5);
        var inside = Group(11, 1, 12, 1);
        var handlerFirst = builder.Build([container, inside]);
        Assert.Same(container, handlerFirst[inside]);

        var filtered = Group(10, 10, 30, 5, filterOffset: 0);
        var filteredInside = Group(11, 1, 12, 1);
        Assert.Same(filtered, builder.Build([filtered, filteredInside])[filteredInside]);
    }

    // Forms of a group whose clauses differ are searched, each by its own clauses.
    [Fact]
    public void FormsWithDifferentClausesAreSearched()
    {
        var outer = Group(0, 40, 40, 10);
        var form = Group(5, 5, 10, 5);
        var longer = Group(5, 5, 10, 8);

        Assert.Equal("The sweep searched.", Assert.Throws<InvalidOperationException>(
            () => new NwDraft.ExceptionGroupParentMapBuilder(new UnaskedScopeFinder()).Build([outer, form, longer]))
            .Message);
        var parents = CreateBuilder().Build([outer, form, longer]);
        Assert.Same(outer, parents[form]);
        Assert.Same(outer, parents[longer]);
    }

    // A group's handler inside another of its handlers, or in the gap between another group's try and handler inside
    // it: clauses that do not follow one another go to the search.
    [Fact]
    public void ClausesNestedInOneAnotherAreSearched()
    {
        var inOwnHandler = Group(0, 5, (null, 10, 30), (null, 20, 5));
        var inTry = Group(1, 1, 2, 1);
        AssertSearched([inOwnHandler, inTry], [null, inOwnHandler]);

        var aroundAGap = Group(0, 5, (null, 10, 30), (null, 20, 5));
        var withAGap = Group(15, 3, 26, 4);
        AssertSearched([aroundAGap, withAGap], [null, aroundAGap]);
    }

    private static void AssertSearched(
        NwDraft.StructuredExceptionGroupDraft[] groups,
        NwDraft.StructuredExceptionGroupDraft?[] parents)
    {
        Assert.Equal("The sweep searched.", Assert.Throws<InvalidOperationException>(
            () => new NwDraft.ExceptionGroupParentMapBuilder(new UnaskedScopeFinder()).Build([.. groups])).Message);
        var searched = CreateBuilder().Build([.. groups]);
        for (var group = 0; group < groups.Length; group++)
        {
            Assert.Same(parents[group], searched[groups[group]]);
        }
    }

    // Groups placed in [start, ...) as siblings, each nesting more in its try, filter or handler; returns the end.
    private static int Generate(Random random, List<NwDraft.StructuredExceptionGroupDraft> groups, int start, int depth)
    {
        var position = start;
        var siblings = depth == 0 ? 0 : random.Next(0, 3);
        for (var sibling = 0; sibling < siblings; sibling++)
        {
            position += random.Next(0, 2);
            var tryStart = position;
            var tryEnd = Math.Max(Generate(random, groups, tryStart, depth - 1), tryStart + 1) + random.Next(0, 2);
            // One to three clauses one after another, each a handler with or without a filter before it.
            var clauses = new List<(int? Filter, int Handler, int Length)>();
            position = tryEnd;
            for (var clause = random.Next(1, 4); clause > 0; clause--)
            {
                int? filter = random.Next(3) == 0 ? position : null;
                var handlerStart = filter is int filterStart
                    ? Math.Max(Generate(random, groups, filterStart, depth - 1), filterStart + 1) + random.Next(0, 2)
                    : position;
                var handlerEnd = Math.Max(Generate(random, groups, handlerStart, depth - 1), handlerStart + 1) +
                    random.Next(0, 2);
                clauses.Add((filter, handlerStart, handlerEnd - handlerStart));
                position = handlerEnd + random.Next(0, 2);
            }
            var group = Group(tryStart, tryEnd - tryStart, [.. clauses]);
            groups.Insert(random.Next(groups.Count + 1), group);
            if (random.Next(4) == 0)
            {
                groups.Insert(random.Next(groups.Count + 1), group with { ContinuationJoinBlock = 7 });
            }
        }
        return position;
    }

    private sealed class UnaskedScopeFinder : IExceptionScopeFinder
    {
        public ExceptionScope? Find(ExceptionGroupSource container, ExceptionGroupSource candidate) =>
            throw new InvalidOperationException("The sweep searched.");
    }

    private static NwDraft.IExceptionGroupParentMapBuilder CreateBuilder() =>
        Assert.IsAssignableFrom<NwDraft.IExceptionGroupParentMapBuilder>(
            new NwDraft.ExceptionGroupParentMapBuilder(new ExceptionScopeFinder()));

    private static NwDraft.StructuredExceptionGroupDraft Group(
        int tryOffset,
        int tryLength,
        params (int? Filter, int Handler, int Length)[] clauses) =>
        new(
            tryOffset,
            tryLength,
            [],
            [.. clauses.Select(clause => new NwDraft.StructuredExceptionClauseDraft(
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    tryOffset,
                    tryLength,
                    clause.Handler,
                    clause.Length,
                    null,
                    clause.Filter),
                NwDraft.StructuredSequenceDraft.Empty,
                null))],
            []);

    private static NwDraft.StructuredExceptionGroupDraft Group(
        int tryOffset,
        int tryLength,
        int handlerOffset,
        int handlerLength,
        int? filterOffset = null) =>
        new(
            tryOffset,
            tryLength,
            [],
            [new NwDraft.StructuredExceptionClauseDraft(
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    tryOffset,
                    tryLength,
                    handlerOffset,
                    handlerLength,
                    null,
                    filterOffset),
                NwDraft.StructuredSequenceDraft.Empty,
                null)],
            []);
}
