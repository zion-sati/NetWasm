// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaGraphBuilderTests
{
    [Fact]
    public void KeepsTheReachableBlocksWithEachEdgeOnce()
    {
        var method = BlockMethods.Of(
            Block(0, [0], Either(1, 1, 1)),
            Block(1, [2], new StructuredBranchExit(3, Id(2))),
            Block(2, [4], new StructuredLeaveExit(5, Id(3))),
            Block(3, [6], new StructuredFallthroughExit(Id(9))),
            Block(4, [7], new StructuredFallthroughExit(null)));

        var graph = new AggregateSsaGraphBuilder().Build(method);

        Assert.Equal(Id(0), graph.Entry);
        Assert.Equal([0, 1, 2, 3], graph.Blocks.Keys.Select(block => block.Value).Order());
        Assert.Equal([Id(1)], graph.Successors[Id(0)]);
        Assert.Equal([Id(2)], graph.Successors[Id(1)]);
        Assert.Equal([Id(3)], graph.Successors[Id(2)]);
        Assert.Empty(graph.Successors[Id(3)]);
        Assert.Empty(graph.Predecessors[Id(0)]);
        Assert.Equal([Id(0)], graph.Predecessors[Id(1)]);
        Assert.Equal(Id(2), graph.BlockByInstruction[4]);
        Assert.False(graph.BlockByInstruction.ContainsKey(7));
    }

    // A block that ends with no successor, and a join that two blocks reach.
    [Fact]
    public void ListsEveryPredecessorOfAJoin()
    {
        var graph = new AggregateSsaGraphBuilder().Build(Diamond());

        Assert.Equal([1, 2], graph.Predecessors[Id(3)].Select(block => block.Value).Order());
        Assert.Empty(graph.Successors[Id(3)]);
    }
}
