// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaStateSolverTests
{
    private static AggregateSsaValues Values(
        IEnumerable<((StructuredBlockId, ManagedAggregateSsaLane) Key, ManagedAggregateSsaValue Value)>? phis = null,
        IEnumerable<((int, ManagedAggregateSsaLane) Key, ManagedAggregateSsaValue Value)>? stores = null) =>
        new(State((0, 0), (4, 1)),
            (phis ?? []).ToImmutableDictionary(pair => pair.Key, pair => pair.Value),
            (stores ?? []).ToImmutableDictionary(pair => pair.Key, pair => pair.Value), []);

    // The loop's header takes its merge, and what it stores reaches the block after it.
    [Fact]
    public void CarriesEachValueAlongTheFlow()
    {
        var inputs = Inputs([Lane(0), Lane(4)], [Access(2, 0, writes: true), Access(3, 4, writes: false)],
            [Call(5, reload: true)]);
        var values = Values(
            [((Id(1), Lane(0)), Value(2))],
            [((2, Lane(0)), Value(3)), ((5, Lane(0)), Value(4)), ((5, Lane(4)), Value(5))]);

        var states = new AggregateSsaStateSolver().Solve(Graph(Loop()), inputs, values);

        Assert.Equal(State((0, 0), (4, 1)), states.Entry[Id(0)]);
        Assert.Equal(State((0, 2), (4, 1)), states.Entry[Id(1)]);
        Assert.Equal(State((0, 3), (4, 1)), states.Exit[Id(1)]);
        Assert.Equal(State((0, 3), (4, 1)), states.Entry[Id(2)]);
        Assert.Equal(State((0, 4), (4, 5)), states.Exit[Id(2)]);
    }

    // A predecessor numbered after its successor has no exit on the first pass, and a block no edge
    // reaches starts from the initial values.
    [Fact]
    public void RevisitsUntilEveryBlockSettles()
    {
        var method = BlockMethods.Of(
            Block(0, [0], new StructuredBranchExit(1, Id(2))),
            Block(1, [2], Return(3)),
            Block(2, [4], new StructuredBranchExit(5, Id(1))));
        var graph = Graph(method);
        graph = graph with { Blocks = graph.Blocks.Add(Id(9), Block(9, [8], Return(9))), Predecessors = graph.Predecessors.Add(Id(9), []) };

        var states = new AggregateSsaStateSolver().Solve(graph, Inputs([Lane(0), Lane(4)], [Access(4, 0, writes: true)]),
            Values(stores: [((4, Lane(0)), Value(2))]));

        Assert.Equal(State((0, 2), (4, 1)), states.Entry[Id(1)]);
        Assert.Equal(State((0, 0), (4, 1)), states.Entry[Id(9)]);
    }
}
