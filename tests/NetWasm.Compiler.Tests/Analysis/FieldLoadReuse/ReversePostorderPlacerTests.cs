// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class ReversePostorderPlacerTests
{
    private readonly ReversePostorderPlacer _placer = new();

    [Fact]
    public void ABlockComesAfterEveryBlockThatReachesItOutsideALoop()
    {
        var graph = Graph(Body(new CilBuilder()
            .Op(CilOperation.LoadInt32, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Branch(CilOperation.Branch, "join")
            .Label("other").Branch(CilOperation.Branch, "join")
            .Label("join").Op(CilOperation.LoadInt32, 0).Branch(CilOperation.BranchIfTrue, "join").Return()));

        var places = _placer.Place(graph, [graph.Entry.Index]);

        Assert.Equal(Enumerable.Range(0, graph.Blocks.Length), places.Order());
        Assert.Equal(0, places[graph.Entry.Index]);
        foreach (var block in graph.Blocks)
        {
            foreach (var successor in graph.Successors[block.Index].Where(successor => successor != block.Index))
            {
                Assert.True(places[block.Index] < places[successor]);
            }
        }
    }

    [Fact]
    public void ASecondRootReachesWhatTheFirstDoesNot()
    {
        var graph = Graph(Body(new CilBuilder().Return().Label("handler").Return()));
        var last = graph.Blocks.Length - 1;

        var places = _placer.Place(graph, [graph.Entry.Index, last, graph.Entry.Index]);

        Assert.Equal(1, places[graph.Entry.Index]);
        Assert.Equal(0, places[last]);
    }
}
