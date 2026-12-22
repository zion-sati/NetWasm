// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The group each group nests in.
public sealed class ExceptionGroupParentFinderTests
{
    private readonly ExceptionGroupParentFinder _finder = new();

    [Fact]
    public void AGroupNestsInTheShortestScopeAroundIt()
    {
        var outer = Group(Finally(0, 6, 6, 2));
        var middle = Group(Finally(1, 4));
        var inTry = Group(Finally(2, 1));
        var inHandler = Group(Finally(6, 1));
        var apart = Group(Finally(8, 1));

        var parents = _finder.Find([inHandler, inTry, apart, middle, outer]);

        Assert.Equal(3, parents.Count);
        Assert.Same(middle, parents[inTry]);
        Assert.Same(outer, parents[middle]);
        Assert.Same(outer, parents[inHandler]);
    }

    [Fact]
    public void AGroupInAFilterNestsInTheFiltersGroup()
    {
        var outer = Group(Filter(0, 1, filter: 1, handler: 5));
        var inFilter = Group(Finally(2, 1));

        Assert.Same(outer, Assert.Single(_finder.Find([outer, inFilter])).Value);
    }

    // A scope that ends inside the group does not hold it, and of two that are one range the earlier group is the parent.
    [Fact]
    public void AScopeHoldsAGroupToTheEndOfItsCodeAndTheEarlierGroupWinsATie()
    {
        var child = Group(Finally(1, 1, 5));
        var cut = Group(Finally(0, 4, 8));
        var first = Group(Finally(0, 7, 8));
        var second = Group(Finally(9, 1, 0, 7));

        Assert.Same(first, _finder.Find([child, cut, first, second])[child]);
        Assert.Same(second, _finder.Find([child, cut, second, first])[child]);
    }
}
