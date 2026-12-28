// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class AllocationGrouperTests
{
    private readonly Locals _locals = new();

    // The first instruction of each allocation, those of a group together.
    private string Group(params ReplaceableAllocation[] allocations) => string.Join(" | ", new AllocationGrouper(_locals)
        .Group(Facts(Body(new CilBuilder().Return())), allocations).Select(static group => string.Join(" ", group.Select(static allocation => allocation.Index))));

    private static ReplaceableAllocation Made(int index, bool other = false) => Allocation(index, index) with { Type = other ? Other : Pair };

    [Fact]
    public void AllocationsALocalHoldsTogetherAreOneGroup()
    {
        _locals.Reached[0] = [0, 7];
        _locals.Reached[1] = [1];
        _locals.Reached[2] = [2, 7];

        Assert.Equal("0 2 | 1", Group(Made(0), Made(1), Made(2)));
    }

    // The third joins the two before it, and the fourth meets the second alone.
    [Fact]
    public void GroupsThatAnAllocationJoinsAreOne()
    {
        _locals.Reached[0] = [0, 5];
        _locals.Reached[1] = [1, 6, 8];
        _locals.Reached[2] = [6, 5];
        _locals.Reached[3] = [8];

        Assert.Equal("0 1 2 3", Group(Made(0), Made(1), Made(2), Made(3)));
    }

    [Fact]
    public void ObjectsOfTwoClassesAreNotGrouped()
    {
        _locals.Reached[0] = _locals.Reached[1] = _locals.Reached[2] = _locals.Reached[3] = [9];

        Assert.Equal("0 2 | 1 3", Group(Made(0), Made(1, other: true), Made(2), Made(3, other: true)));
    }

    // The only allocation of its class meets no other.
    [Fact]
    public void AnOnlyAllocationsLocalsAreNotRead()
    {
        Assert.Equal("0 | 1", Group(Made(0), Made(1, other: true)));
        Assert.Equal(0, _locals.Asked);
        Assert.Equal("", Group());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new AllocationGrouper(null!));
        Assert.Throws<ArgumentNullException>(() => new AllocationGrouper(_locals).Group(null!, []));
        Assert.Throws<ArgumentNullException>(() => new AllocationGrouper(_locals).Group(Facts(Body(new CilBuilder().Return())), null!));
    }

    // The locals each allocation reaches, by the local it is stored to.
    private sealed class Locals : IObjectLocalFinder
    {
        public Dictionary<int, HashSet<int>> Reached { get; } = [];

        public int Asked { get; private set; }

        public IReadOnlySet<int> Find(ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations)
        {
            Asked++;
            return Reached[Assert.Single(allocations).Local];
        }
    }
}
