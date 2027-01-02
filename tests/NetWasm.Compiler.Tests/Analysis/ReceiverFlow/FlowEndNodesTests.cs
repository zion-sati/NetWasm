// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The nodes kept at one end of a call are the ones the graph gives for the same keys, whatever order they are asked in.
public sealed class FlowEndNodesTests
{
    private static readonly AssemblyIdentity Assembly = new("FlowEnds");
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixture", "Holder", false);

    [Fact]
    public void EachNodeIsTheGraphsForItsKeyAndIsAskedForOnce()
    {
        var graph = Graph();
        var nodes = new FlowEndNodes(graph, "M", FlowNodeKind.Parameter, ReferentVariable.Parameter);

        // The later place first: the earlier ones are not made for it.
        var (value, read, write, returned) = (nodes.Value(2, Holder), nodes.ReferentRead(2, Holder), nodes.ReferentWrite(2, Holder), nodes.Return(Holder));
        var first = nodes.Value(0, Holder);

        Assert.Equal([0, 1, 2, 3, 4], [value, read, write, returned, first]);
        Assert.Equal([value, read, write, returned, first],
            [nodes.Value(2, Holder), nodes.ReferentRead(2, Holder), nodes.ReferentWrite(2, Holder), nodes.Return(Holder), nodes.Value(0, Holder)]);
        Assert.Equal(value, graph.Id(new FlowNodeKey(FlowNodeKind.Parameter, "M", 2)));
        Assert.Equal(read, graph.Id(FlowNodeKey.ReferentRead(ReferentVariable.Parameter, "M", 2)));
        Assert.Equal(write, graph.Id(FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, "M", 2)));
        Assert.Equal(returned, graph.Id(new FlowNodeKey(FlowNodeKind.Return, "M")));
        Assert.Equal(first, graph.Id(new FlowNodeKey(FlowNodeKind.Parameter, "M", 0)));
    }

    [Fact]
    public void ACallsNodesAreItsArguments()
    {
        var graph = Graph();
        var nodes = new FlowEndNodes(graph, "site", FlowNodeKind.Argument, ReferentVariable.SiteArgument);

        Assert.Equal(nodes.Value(1, null), graph.Id(new FlowNodeKey(FlowNodeKind.Argument, "site", 1)));
        Assert.Equal(nodes.ReferentRead(1, Holder), graph.Id(FlowNodeKey.ReferentRead(ReferentVariable.SiteArgument, "site", 1)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new FlowEndNodes(null!, "M", FlowNodeKind.Parameter, ReferentVariable.Parameter));
        Assert.Throws<ArgumentNullException>(() => new FlowEndNodes(Graph(), null!, FlowNodeKind.Parameter, ReferentVariable.Parameter));
    }

    private static ReceiverFlowGraph Graph() => new(new Unasked(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), new RetypedReferences());

    private sealed class Unasked : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => throw new InvalidOperationException();
    }
}
