// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class AddedLeavePlacerTests
{
    private readonly AddedLeavePlacer _placer = new();

    [Fact]
    public void PlacesTheAddedLeaveAtTheEndOfItsScope()
    {
        var placement = _placer.Place(Nested, NestedPlan());

        Assert.Equal(7, placement.Length);
        Assert.Equal([(4, new ChainStep(0, 5))], placement.AddedAt.Select(pair => (pair.Key, Assert.Single(pair.Value))));
        Assert.Equal([(0, 0), (1, 1), (2, 2), (3, 3), (4, 5), (5, 6), (6, 7)], Sorted(placement.Starts));
        Assert.Equal([(new ChainStep(0, 5), 4)], placement.AddedIndices.Select(pair => (pair.Key, pair.Value)));
        Assert.Equal([(4, 4)], Sorted(placement.AddedBases));
    }

    [Fact]
    public void AnInnerScopesLeavesComeBeforeAnOuterOnesWhereTheyEndTogether()
    {
        var scopes = new ExceptionScopes([new(0, 6), new(2, 6)], [-1, 0], [0, 1]);
        var plan = new ChainPlan(scopes, new ChainHops(
            [new ChainStep(0, 9), new ChainStep(1, 9)],
            new Dictionary<ChainStep, int>(),
            new Dictionary<int, ChainStep>()));
        ImmutableArray<CilInstruction> instructions = [.. Enumerable.Range(0, 8).Select(offset => At(offset, CilOperation.Nop))];

        var placement = _placer.Place(instructions, plan);

        Assert.Equal([new ChainStep(1, 9), new ChainStep(0, 9)], placement.AddedAt[6]);
        Assert.Equal(6, placement.AddedIndices[new ChainStep(1, 9)]);
        Assert.Equal(7, placement.AddedIndices[new ChainStep(0, 9)]);
        Assert.Equal([(6, 6)], Sorted(placement.AddedBases));
        Assert.Equal(8, placement.Starts[6]);
        Assert.Equal(10, placement.Length);
    }

    [Fact]
    public void ALeaveAddedAtTheEndOfTheMethodComesAfterItsLastInstruction()
    {
        var plan = new ChainPlan(new ExceptionScopes([new(0, 3)], [-1], [0]), new ChainHops(
            [new ChainStep(0, 5)],
            new Dictionary<ChainStep, int>(),
            new Dictionary<int, ChainStep>()));

        var placement = _placer.Place([At(0, CilOperation.Nop), At(1, CilOperation.Nop), At(2, CilOperation.Return)], plan);

        Assert.Equal(3, placement.AddedIndices[new ChainStep(0, 5)]);
        Assert.Equal([(3, 3)], Sorted(placement.AddedBases));
        Assert.Equal(4, placement.Starts[3]);
        Assert.Equal(4, placement.Length);
    }

    private static (int Key, int Value)[] Sorted(IReadOnlyDictionary<int, int> map) =>
        [.. map.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value))];
}
