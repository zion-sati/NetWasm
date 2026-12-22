// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaHeldStoreEliderTests
{
    private static ManagedAggregateSsaMaterialization Stores(int offset, params (int Lane, int Value)[] values) =>
        new(Call(offset), [.. values.Select(value => new ManagedAggregateSsaLaneValue(Lane(value.Lane), Value(value.Value)))]);

    private static ImmutableArray<ManagedAggregateSsaLaneValue> Held(int lane, int value) => [new(Lane(lane), Value(value))];

    [Fact]
    public void LeavesOutWhatTheFrameAlreadyHolds()
    {
        var method = BlockMethods.Of(Block(0, [0, 1, 2], Return(3)));
        ManagedAggregateSsaMaterialization[] calls =
        [
            Stores(0, (0, 1), (4, 2)),
            Stores(1, (0, 1), (4, 3)) with { Reloads = Held(0, 5) },
            Stores(2, (0, 5), (4, 3)),
        ];

        var kept = new AggregateSsaHeldStoreElider().Elide(Graph(method), [.. calls], [Id(0), Id(0), Id(0)], []);

        Assert.Equal(2, kept[0].Values.Length);
        Assert.Equal([4], kept[1].Values.Select(value => value.Lane.ByteOffset));
        Assert.Empty(kept[2].Values);
    }

    // The frame holds a lane at a join only when every path into it left the same value there, or,
    // where a phi merges the paths' values, each path left its own input. An unreached block keeps
    // its stores.
    [Theory]
    [InlineData("same", 0)]
    [InlineData("differs", 1)]
    [InlineData("missing", 1)]
    [InlineData("phi held", 0)]
    [InlineData("phi stale", 1)]
    [InlineData("phi missing", 1)]
    public void HoldsALaneAtAJoinOnlyWhereEveryPathDoes(string paths, int stored)
    {
        var right = paths switch { "differs" => 2, "phi held" or "phi stale" => 2, _ => 1 };
        ManagedAggregateSsaMaterialization[] calls =
        [
            Stores(2, (0, 1)),
            paths is "missing" or "phi missing" ? Stores(4) : Stores(4, (0, right)),
            Stores(6, (0, paths.StartsWith("phi", System.StringComparison.Ordinal) ? 9 : 1)),
        ];
        ImmutableArray<ManagedAggregateSsaPhi> phis = paths.StartsWith("phi", System.StringComparison.Ordinal)
            ?
            [
                new(Id(3), Lane(0), Value(9), ImmutableDictionary<StructuredBlockId, ManagedAggregateSsaValue>.Empty
                    .Add(Id(1), Value(1)).Add(Id(2), Value(paths == "phi stale" ? 7 : 2))),
            ]
            : [];
        var graph = Graph(Diamond());
        graph = graph with { Blocks = graph.Blocks.Add(Id(9), Block(9, [8], Return(9))) };

        var kept = new AggregateSsaHeldStoreElider()
            .Elide(graph, [.. calls, Stores(8, (0, 1))], [Id(1), Id(2), Id(3), Id(9)], phis);

        Assert.Equal(stored, kept[2].Values.Length);
        Assert.Single(kept[3].Values);
    }

    // A block's held values stopped changing only when its exit holds the same value in every lane.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void HeldValuesSettleOnlyWhenEveryLaneHoldsTheSameValue(int change, bool same)
    {
        var first = new ManagedAggregateSsaLane(new(ManagedAggregateStorageKind.Local, 0), 0);
        var second = new ManagedAggregateSsaLane(new(ManagedAggregateStorageKind.Local, 0), 4);
        var prior = ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>.Empty
            .Add(first, new(1)).Add(second, new(2));
        var exit = change switch
        {
            0 => prior,
            1 => prior.Remove(second),
            2 => prior.Remove(second).Add(new(new(ManagedAggregateStorageKind.Argument, 0), 4), new(2)),
            _ => prior.SetItem(second, new(3)),
        };

        Assert.Equal(same, AggregateSsaHeldStoreElider.HoldsTheSame(prior, exit));
    }

    // A loop's header is reached from itself, and settles.
    [Fact]
    public void SettlesAroundALoop()
    {
        var kept = new AggregateSsaHeldStoreElider()
            .Elide(Graph(Loop()), [Stores(0, (0, 1)), Stores(2, (0, 1))], [Id(0), Id(1)], []);

        Assert.Empty(kept[1].Values);
    }
}
