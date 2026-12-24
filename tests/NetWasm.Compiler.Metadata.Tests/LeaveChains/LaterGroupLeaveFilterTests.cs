// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class LaterGroupLeaveFilterTests
{
    [Fact]
    public void SetsAsideLeavesWhoseHopWouldPassALaterGroup()
    {
        var kept = new LaterGroupLeaveFilter(new FakeGroupEnds(LaterGroupEnds())).Filter(LaterGroupExits(), LaterGroupScopes, LaterGroupRegions);

        Assert.Empty(kept);
    }

    [Fact]
    public void KeepsLeavesWithNoLaterGroupToPass()
    {
        var kept = new LaterGroupLeaveFilter(new FakeGroupEnds(new Dictionary<ScopeRange, int> { [new(0, 2)] = 4, [new(2, 4)] = 4 }))
            .Filter(NestedExits(), NestedScopes, NestedRegions);

        Assert.Equal([1, 3], kept.Keys.Order());
        Assert.Equal([1, 0], kept[1].Scopes);
    }

    [Fact]
    public void KeepsLeavesWhoseNextGroupStartsPastTheScopeTheyHopTo()
    {
        ImmutableArray<CilExceptionRegion> regions = [.. NestedRegions, Finally(10, 1, 11, 1)];

        var kept = new LaterGroupLeaveFilter(new FakeGroupEnds(new Dictionary<ScopeRange, int> { [new(0, 2)] = 4, [new(2, 4)] = 4 }))
            .Filter(NestedExits(), NestedScopes, regions);

        Assert.Equal([1, 3], kept.Keys.Order());
    }

    [Fact]
    public void ReadsTheGroupEndsOfTheRegions()
    {
        var groupEnds = new FakeGroupEnds(LaterGroupEnds());

        new LaterGroupLeaveFilter(groupEnds).Filter(LaterGroupExits(), LaterGroupScopes, LaterGroupRegions);

        Assert.Equal([LaterGroupRegions], groupEnds.Asked);
    }

    [Fact]
    public void RequiresTheGroupEndFinder() =>
        Assert.Throws<ArgumentNullException>(() => new LaterGroupLeaveFilter(null!));

    private sealed class FakeGroupEnds(IReadOnlyDictionary<ScopeRange, int> ends) : IGroupEndFinder
    {
        public List<ImmutableArray<CilExceptionRegion>> Asked { get; } = [];

        public IReadOnlyDictionary<ScopeRange, int> Find(ImmutableArray<CilExceptionRegion> regions)
        {
            Asked.Add(regions);
            return ends;
        }
    }
}
