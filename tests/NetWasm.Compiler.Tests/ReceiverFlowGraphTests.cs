// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ReceiverFlowGraphTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Animal = Type("Animal");
    private static readonly CliTypeIdentity Cat = Type("Cat");
    private static readonly CliTypeIdentity Dog = Type("Dog");
    private static readonly CliTypeIdentity Stone = Type("Stone");

    [Fact]
    public void AValueTravelsAlongEveryEdgeOnce()
    {
        var graph = Graph();
        var (a, b, c) = (graph.Id(Key("a")), graph.Id(Key("b")), graph.Id(Key("c")));
        graph.AddEdge(a, b, []);
        graph.AddEdge(b, c, []);
        graph.AddEdge(c, a, []);
        graph.AddObject(a, new FlowObject.Exact(Cat));

        graph.Propagate();

        Assert.Equal(["Cat"], Names(graph.Value(Key("c"))));
        Assert.True(graph.Value(Key("a")).IsPrecise);
        Assert.False(graph.HasPending);
    }

    // An edge is a target and its casts, type by type and in order; adding one again adds nothing, whether its source has
    // few edges (searched) or many (a set).
    [Theory]
    [InlineData(3)]
    [InlineData(40)]
    public void AnEdgeIsAddedOnce(int targets)
    {
        var graph = Graph();
        var source = graph.Id(Key("source"));
        var ends = Enumerable.Range(0, targets).Select(index => graph.Id(Key($"target{index}"))).ToArray();
        for (var round = 0; round < 2; round++)
        {
            foreach (var end in ends)
            {
                graph.AddEdge(source, end, []);
                graph.AddEdge(source, end, [Animal]);
                graph.AddEdge(source, end, [Animal, Stone]);
                graph.AddEdge(source, end, [Stone, Animal]);
                graph.AddEdge(source, end, [Type("Animal"), Type("Stone")]);
            }
            graph.AddEdge(source, source, []);
        }

        Assert.Equal(targets * 4, graph.EdgeCount);
    }

    [Fact]
    public void ACastDropsOnlyTypesThatCanNeverPassAndBoundsTopValues()
    {
        var graph = Graph();
        var (source, target) = (graph.Id(Key("source")), graph.Id(Key("target")));
        graph.AddEdge(source, target, [Animal]);
        graph.AddObject(source, new FlowObject.Exact(Cat));
        graph.AddObject(source, new FlowObject.Exact(Stone));
        graph.AddTop(source, new FlowBound([], "unknown"));

        graph.Propagate();

        var value = graph.Value(Key("target"));
        Assert.Equal(["Cat"], Names(value));
        var bound = Assert.Single(value.Tops);
        Assert.Equal([Animal], bound.Types);
        Assert.Equal("unknown", bound.Cause);
    }

    [Fact]
    public void AnEdgeAddedLaterCarriesWhatItsSourceAlreadyHolds()
    {
        var graph = Graph();
        var (source, target) = (graph.Id(Key("source")), graph.Id(Key("target")));
        graph.AddObject(source, new FlowObject.Exact(Dog));
        graph.Propagate();

        graph.AddEdge(source, target, []);
        graph.Propagate();

        Assert.Equal(["Dog"], Names(graph.Value(Key("target"))));
    }

    [Fact]
    public void AWatcherSeesWhatTheNodeHoldsAndWhatItGains()
    {
        var graph = Graph();
        var node = graph.Id(Key("node"));
        graph.AddObject(node, new FlowObject.Exact(Cat));
        graph.Propagate();
        var seen = new List<string>();

        graph.Watch(node, (item, bound) => seen.Add(item?.Type.FullName ?? bound!.Cause));
        graph.AddObject(node, new FlowObject.Exact(Dog));
        graph.AddTop(node, new FlowBound([Animal], "boundary"));
        graph.Propagate();

        Assert.Equal(["Cat", "Dog", "boundary"], seen);
    }

    [Fact]
    public void MoreTypesThanTheCapMakeTheNodeTopBoundedByItsDeclaredType()
    {
        var graph = Graph();
        var node = graph.Id(Key("node"), Animal);
        for (var index = 0; index <= ReceiverFlowGraph.MaximumObjects; index++)
            graph.AddObject(node, new FlowObject.Exact(Type($"Cat{index}")));

        graph.Propagate();

        var bound = Assert.Single(graph.Value(Key("node")).Tops);
        Assert.Equal([Animal], bound.Types);
    }

    [Fact]
    public void MoreBoundsThanTheCapMakeTheNodeTopWithoutABound()
    {
        var graph = Graph();
        var node = graph.Id(Key("node"));
        for (var index = 0; index <= ReceiverFlowGraph.MaximumBounds; index++)
            graph.AddTop(node, new FlowBound([Type($"Bound{index}")], "boundary"));

        Assert.Contains(graph.Value(Key("node")).Tops, static bound => bound.Types.IsEmpty);
    }

    // Past the cap a node keeps a bound of the types every bound shares, which admits all each admits: here each bound
    // requires Animal, so the widened one does too, rather than admitting anything.
    [Fact]
    public void MoreBoundsThanTheCapKeepTheTypesTheyShare()
    {
        var graph = Graph();
        var node = graph.Id(Key("node"));
        for (var index = 0; index <= ReceiverFlowGraph.MaximumBounds; index++)
            graph.AddTop(node, new FlowBound([Animal, Type($"Bound{index}")], "boundary"));

        var tops = graph.Value(Key("node")).Tops;
        Assert.DoesNotContain(tops, static bound => bound.Types.IsEmpty);
        Assert.Contains(tops, bound => bound.Types.SequenceEqual([Animal]));
    }

    // Up to the cap a node holds the same bounds whatever order they come in: here the first or the last one does not
    // require what the others share.
    [Fact]
    public void TheOrderOfABoundDoesNotDecideWhatANodeHolds()
    {
        var bounds = Enumerable.Range(1, ReceiverFlowGraph.MaximumBounds - 1)
            .Select(static index => new FlowBound([Animal, Type($"Bound{index}")], "boundary"))
            .Prepend(new FlowBound([Type("Alone")], "boundary")).ToArray();
        string[] Held(IEnumerable<FlowBound> order)
        {
            var graph = Graph();
            var node = graph.Id(Key("node"));
            foreach (var bound in order) graph.AddTop(node, bound);
            return [.. graph.Value(Key("node")).Tops.Select(static bound => string.Join('&', bound.Types.Select(static type => type.CanonicalName)))
                .Order(StringComparer.Ordinal)];
        }

        var held = Held(bounds);

        Assert.Equal(bounds.Length, held.Length);
        Assert.Equal(held, Held(bounds.Reverse()));
    }

    // A bound another bound of the node includes adds nothing and goes, whichever came first, and does not count
    // toward the cap.
    [Fact]
    public void ANodeKeepsOnlyBoundsNoOtherIncludes()
    {
        var graph = Graph();
        var narrowFirst = graph.Id(Key("narrow first"));
        graph.AddTop(narrowFirst, new FlowBound([Animal, Cat], "boundary"));
        graph.AddTop(narrowFirst, new FlowBound([Animal], "boundary"));
        var wideFirst = graph.Id(Key("wide first"));
        graph.AddTop(wideFirst, new FlowBound([Animal], "boundary"));
        for (var index = 0; index <= ReceiverFlowGraph.MaximumBounds; index++)
            graph.AddTop(wideFirst, new FlowBound([Animal, Type($"Bound{index}")], "boundary"));

        foreach (var key in new[] { "narrow first", "wide first" })
        {
            var tops = graph.Value(Key(key)).Tops;
            Assert.Single(tops);
            Assert.Equal([Animal], tops[0].Types);
            Assert.Equal("boundary", tops[0].Cause);
        }
    }

    // A bound that replaces one the node already sent on reaches its successors and the edges it gains later.
    [Fact]
    public void ABoundThatIncludesASentOneReachesTheSuccessors()
    {
        var graph = Graph();
        var source = graph.Id(Key("source"));
        var target = graph.Id(Key("target"));
        graph.AddEdge(source, target, []);
        graph.AddTop(source, new FlowBound([Animal, Cat], "boundary"));
        graph.Propagate();
        graph.AddTop(source, new FlowBound([Animal], "boundary"));
        var later = graph.Id(Key("later"));
        graph.AddEdge(source, later, []);
        graph.Propagate();

        Assert.Equal([Animal], Assert.Single(graph.Value(Key("target")).Tops).Types);
        Assert.Equal([Animal], Assert.Single(graph.Value(Key("later")).Tops).Types);
    }

    // Past the cap a node that holds only delegates the analysis saw made keeps a followed bound: an invoke of what it
    // holds calls each delegate the analysis knows, and none made where it does not see. The first other object the
    // node stops listing gives it a bound like any other, which replaces the followed one.
    [Fact]
    public void PastTheCapDelegatesTheAnalysisSawMadeKeepAFollowedBound()
    {
        var graph = Graph();
        var node = graph.Id(Key("node"), Animal);
        for (var index = 0; index <= ReceiverFlowGraph.MaximumObjects; index++)
            graph.AddObject(node, new FlowObject.Delegate(Animal, Method(index)));
        Assert.True(Assert.Single(graph.Value(Key("node")).Tops).Followed);

        graph.AddObject(node, new FlowObject.Delegate(Animal, Method(0)));
        graph.AddObject(node, new FlowObject.Delegate(Animal, Method(500)));
        Assert.True(Assert.Single(graph.Value(Key("node")).Tops).Followed);

        graph.AddObject(node, new FlowObject.Exact(Animal));
        var bound = Assert.Single(graph.Value(Key("node")).Tops);
        Assert.False(bound.Followed);
        Assert.Equal([Animal], bound.Types);
        graph.AddTop(node, new FlowBound([Animal], "more than 64 types") { Followed = true });
        Assert.False(Assert.Single(graph.Value(Key("node")).Tops).Followed);
    }

    [Fact]
    public void ATypeIsWithinABoundWhenItPassesEveryTypeOfIt()
    {
        var graph = Graph();

        Assert.True(graph.Within(Cat, new FlowBound([Animal], "boundary")));
        Assert.False(graph.Within(Stone, new FlowBound([Animal], "boundary")));
        Assert.True(graph.Within(Stone, new FlowBound([], "unknown")));
    }

    private static ReceiverFlowGraph Graph() => new(new Hierarchy(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), new RetypedReferences());

    private static FlowNodeKey Key(string name) => new(FlowNodeKind.Local, name);

    private static MethodInstanceModel Method(int row) => new(
        new(new(Assembly, 0x06000001 + row), new EntityKey(Assembly, 0x02000001), $"M{row}", false, null!, 0), Animal, [],
        null!);

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "", name, isValueType: false);

    private static string[] Names(FlowValue value) => [.. value.Objects.Select(static item => item.Type.FullName!).Order()];

    // Cats and dogs are animals; nothing else is related.
    private sealed class Hierarchy : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(candidate.Equals(target) || target.Equals(Animal) && candidate.FullName!.StartsWith("Cat", System.StringComparison.Ordinal) ||
                target.Equals(Animal) && candidate.Equals(Dog)
                ? TypeRelationshipCharacteristics.Hierarchy
                : TypeRelationshipCharacteristics.None);
    }
}
