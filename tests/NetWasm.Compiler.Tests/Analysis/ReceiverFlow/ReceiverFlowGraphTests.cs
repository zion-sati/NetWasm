// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class ReceiverFlowGraphTests
{
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(new AssemblyIdentity("FlowGraph"), "Fixture", "Holder", false);

    // A watcher added after a node's bounds were delivered hears them at once; an edge given no casts (a default array)
    // carries everything; a node never made holds nothing.
    [Fact]
    public void ALateWatcherHearsDeliveredBoundsAndAnEdgeWithoutCastsCarriesThem()
    {
        var graph = new ReceiverFlowGraph(new Compatible(), new TypeNumbering());
        var first = new FlowNodeKey(FlowNodeKind.Parameter, "M", 0);
        var second = new FlowNodeKey(FlowNodeKind.Parameter, "M", 1);
        var node = graph.Id(first);
        graph.AddTop(node, FlowBound.Of(Holder, "test"));
        graph.Propagate();
        var heard = new List<FlowBound?>();

        graph.Watch(node, (_, bound) => heard.Add(bound));
        graph.AddEdge(node, graph.Id(second), default);
        graph.Propagate();

        Assert.Equal([Holder], Assert.Single(heard)!.Types);
        Assert.Equal([Holder], Assert.Single(graph.Value(second).Tops).Types);
        var nowhere = graph.Value(new FlowNodeKey(FlowNodeKind.Parameter, "Nowhere", 0));
        Assert.Empty(nowhere.Objects);
        Assert.Empty(nowhere.Tops);
    }

    private sealed class Compatible : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(TypeRelationshipCharacteristics.Hierarchy);
    }
}
