// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Core;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncRouteFinderTests
{
    private readonly RuntimeAsyncRouteFinder _finder = new();

    private readonly Dictionary<int, CilBodyLabel> _labels = Enumerable.Range(0, 20)
        .ToDictionary(offset => offset, _ => new CilBodyLabel());

    // Outermost first: the longest point, then the earliest.
    [Fact]
    public void RoutesEachAwaitThroughItsEnclosingPoints()
    {
        var inner = new RuntimeAsyncPoint(2, 6, true, 2);
        var outer = new RuntimeAsyncPoint(0, 10, false, 1);
        var later = new RuntimeAsyncPoint(12, 16, false, 13);
        var (first, second, third) = (Site(1, 4), Site(2, 8), Site(3, 14));

        var routes = _finder.Find([first, second, third], [inner, outer, later], _labels);

        Assert.Equal([[1, 0], [1], [2]], routes.Chains.Select(chain => chain.ToArray()));
        Assert.Equal([(1, _labels[1]), (2, _labels[1]), (3, _labels[13])], routes.AtStart());
        Assert.Equal([(1, inner.Entry), (2, second.Resume)], routes.At(outer));
        Assert.Equal([(1, first.Resume)], routes.At(inner));
        Assert.Equal([(3, third.Resume)], routes.At(later));
    }

    // Points of one size start in order; points of one size and start stay in the order they were found.
    [Fact]
    public void OrdersPointsOfOneSizeByStartAndThenByTheirOrder()
    {
        RuntimeAsyncPoint[] points =
        [
            new(2, 8, false, 2),
            new(0, 6, false, 0),
            new(0, 6, true, 0),
        ];

        var routes = _finder.Find([Site(1, 4)], [.. points], _labels);

        Assert.Equal([1, 2, 0], Assert.Single(routes.Chains));
    }

    [Fact]
    public void RoutesAnAwaitOutsideEveryPointStraightToItsResumePoint()
    {
        var site = Site(1, 18);

        var routes = _finder.Find([site], [new(0, 4, false, 0)], _labels);

        Assert.Empty(Assert.Single(routes.Chains));
        Assert.Equal([(1, site.Resume)], routes.AtStart());
    }
}
