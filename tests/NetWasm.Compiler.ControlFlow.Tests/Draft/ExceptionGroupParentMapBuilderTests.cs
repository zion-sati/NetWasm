// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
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

    private static NwDraft.IExceptionGroupParentMapBuilder CreateBuilder() =>
        Assert.IsAssignableFrom<NwDraft.IExceptionGroupParentMapBuilder>(
            new NwDraft.ExceptionGroupParentMapBuilder(new ExceptionScopeFinder()));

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
