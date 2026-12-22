// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The groups by nesting.
public sealed class ExceptionGroupTreeBuilderTests
{
    [Fact]
    public void OrdersTopLevelGroupsAndChildrenByTheirTrys()
    {
        var parent = Group(Finally(0, 6));
        var (first, second) = (Group(Finally(1, 1)), Group(Finally(3, 1)));
        var before = Group(Finally(8, 1));
        ExceptionGroupSource[] groups = [before, second, parent, first];
        var scopes = new Scopes();

        var tree = new ExceptionGroupTreeBuilder(new Parents(new() { [second] = parent, [first] = parent }), scopes).Build(groups);

        Assert.Same(groups, tree.Groups);
        Assert.Equal([parent, before], tree.TopLevel);
        Assert.Equal([first, second], tree.Children[parent]);
        Assert.All([first, second, before], group => Assert.Empty(tree.Children[group]));
        Assert.Equal(2, tree.Placements.Count);
        Assert.Equal(new(parent, new(ExceptionScopeKind.Handler, 0, 1, 9)), tree.Placements[first]);
        Assert.Equal(new(parent, new(ExceptionScopeKind.Handler, 0, 3, 9)), tree.Placements[second]);
    }

    private sealed class Parents(Dictionary<ExceptionGroupSource, ExceptionGroupSource> parents) : IExceptionGroupParentFinder
    {
        public IReadOnlyDictionary<ExceptionGroupSource, ExceptionGroupSource> Find(IReadOnlyList<ExceptionGroupSource> groups) => parents;
    }

    // A scope that starts where the candidate does.
    private sealed class Scopes : IExceptionScopeFinder
    {
        public ExceptionScope? Find(ExceptionGroupSource container, ExceptionGroupSource candidate) =>
            new(ExceptionScopeKind.Handler, container.TryOffset, candidate.TryOffset, 9);
    }
}
