// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class FilterFuncletPlannerTests
{
    private static readonly ImmutableDictionary<string, int> NoNumbers = ImmutableDictionary<string, int>.Empty;

    [Fact]
    public void EachFilterClauseNamesItsFunctionByGroupAndPlace()
    {
        var method = Method(Group(0, Catch(), Filter(4)), Group(1, Filter(9)));

        var plan = Planner().Plan([Emission(method)], NoNumbers);

        Assert.Equal([(1, (int?)4), (2, 9)], plan.Funclets.Select(funclet => (funclet.Id, funclet.Clause.FilterOffset)));
        Assert.All(plan.Funclets, funclet => Assert.Same(method, funclet.Method));
        Assert.Equal(2, plan.Ids.Count);
        Assert.Equal(1, plan.Ids[Key(method, 0, 1)]);
        Assert.Equal(2, plan.Ids[Key(method, 1, 0)]);
        Assert.Equal([Key(method, 0, 1).Group, Key(method, 1, 0).Group], plan.Ids.OrderBy(id => id.Value).Select(id => id.Key.Group));
    }

    // A protected block laid out twice is two groups with the same filter.
    [Fact]
    public void GroupsWithTheSameFilterShareItsFunction()
    {
        var first = Filter(4);
        var method = Method(Group(0, first), Group(1, Filter(9)), Group(2, Filter(4)));

        var plan = Planner().Plan([Emission(method)], NoNumbers);

        Assert.Equal(2, plan.Funclets.Length);
        Assert.Same(first, plan.Funclets[0].Clause);
        Assert.Equal([1, 2, 1], Enumerable.Range(0, 3).Select(group => plan.Ids[Key(method, group, 0)]));
    }

    [Fact]
    public void FiltersAtTheSameOffsetOfTwoMethodsAreTwo()
    {
        var first = Method(Group(0, Filter(4)));
        var second = Method(Group(1, Filter(4)));

        var plan = Planner().Plan([Emission(first), Emission(second)], NoNumbers);

        Assert.Equal([first, second], plan.Funclets.Select(funclet => funclet.Method), ReferenceEqualityComparer.Instance);
        Assert.Equal([1, 2], plan.Funclets.Select(funclet => funclet.Id));
    }

    // Another's number, also that of one an edit took away, is never given again.
    [Fact]
    public void AFilterTheRunningProgramHasKeepsItsNumber()
    {
        var method = Method(Group(0, Filter(4)), Group(1, Filter(9)));
        var name = new ByOffset().Name(Emission(method), 9);

        var plan = Planner().Plan([Emission(method)], NoNumbers.Add(name, 2).Add("gone", 5));

        Assert.Equal([(2, (int?)9), (6, 4)], plan.Funclets.Select(funclet => (funclet.Id, funclet.Clause.FilterOffset)));
        Assert.Equal(6, plan.Ids[Key(method, 0, 0)]);
        Assert.Equal(2, plan.Ids[Key(method, 1, 0)]);
        Assert.Equal(NoNumbers.Add(name, 2).Add(new ByOffset().Name(Emission(method), 4), 6), plan.Numbers);
    }

    [Fact]
    public void AMethodWithoutAFilterIsNotWalked()
    {
        var plan = new FilterFuncletPlanner(new NoWalk(), new StructuredExceptionGroupKeyFactory(), new ByOffset())
            .Plan([Emission(Method(Group(0, Catch())))], NoNumbers);

        Assert.Empty(plan.Funclets);
        Assert.Empty(plan.Ids);
    }

    [Fact]
    public void ItRequiresItsCollaboratorsAndMethods()
    {
        var keys = new StructuredExceptionGroupKeyFactory();

        Assert.Throws<ArgumentNullException>(() => new FilterFuncletPlanner(null!, keys, new ByOffset()));
        Assert.Throws<ArgumentNullException>(() => new FilterFuncletPlanner(new NoWalk(), null!, new ByOffset()));
        Assert.Throws<ArgumentNullException>("names", () => new FilterFuncletPlanner(new NoWalk(), keys, null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!, NoNumbers));
        Assert.Throws<ArgumentNullException>("running", () => Planner().Plan([], null!));
    }

    private static FilterFuncletPlanner Planner() => new(new ByNumber(), new StructuredExceptionGroupKeyFactory(), new ByOffset());

    private static StructuredMethodEmission Emission(StructuredMethod method) => new(default!, method);

    private static StructuredMethod Method(params StructuredExceptionGroup[] groups) =>
        ExceptionGroupShapes.Method(groups, [.. groups.Select(group => group.Id)]);

    private static StructuredExceptionGroup Group(int id, params ImmutableArray<StructuredExceptionClause> clauses) =>
        ExceptionGroupShapes.Group(id, [], clauses);

    private static StructuredExceptionClause Catch() =>
        ExceptionGroupShapes.Clause(CilExceptionRegionKind.Catch, StructuredSequence.Empty, null);

    private static StructuredExceptionClause Filter(int offset) =>
        ExceptionGroupShapes.Clause(CilExceptionRegionKind.Filter, StructuredSequence.Empty, StructuredSequence.Empty) with
        {
            FilterOffset = offset,
        };

    private static ExceptionClauseKey Key(StructuredMethod method, int group, int index) =>
        new(new StructuredExceptionGroupKeyFactory().Create(method, new(group)), index);

    private sealed class ByNumber : IExceptionGroupEnumerator
    {
        public IEnumerable<StructuredExceptionGroupId> Enumerate(StructuredMethod method) =>
            method.ExceptionGroups.Keys.OrderBy(id => id.Value);
    }

    private sealed class NoWalk : IExceptionGroupEnumerator
    {
        public IEnumerable<StructuredExceptionGroupId> Enumerate(StructuredMethod method) =>
            throw new InvalidOperationException("The method was walked.");
    }

    private sealed class ByOffset : IFilterNamer
    {
        public string Name(StructuredMethodEmission method, int filterOffset) =>
            $"{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(method.Method)}@{filterOffset}";
    }
}
