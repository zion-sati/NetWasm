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
        var graph = new ReceiverFlowGraph(new Compatible(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), new RetypedReferences());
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

    // A value is what it was cast to last. A type before it in doubt excludes no receiver, one that is not still does.
    [Fact]
    public void ADeclaredTypeInDoubtLeavesABoundOnceTheValueIsCast()
    {
        var (doubted, certain, tested) = (Named("Doubted"), Named("Certain"), Named("Tested"));
        FlowBound Reached(IRetypedReferenceClassifier retyped, params CliTypeIdentity[] casts)
        {
            var graph = new ReceiverFlowGraph(new Compatible(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), retyped);
            var (from, to) = (new FlowNodeKey(FlowNodeKind.Parameter, "M", 0), new FlowNodeKey(FlowNodeKind.Parameter, "M", 1));
            graph.AddTop(graph.Id(from), FlowBound.Of(casts[0], "test"));
            graph.AddEdge(graph.Id(from), graph.Id(to), [.. casts[1..]]);
            graph.Propagate();
            return Assert.Single(graph.Value(to).Tops);
        }

        Assert.Equal([doubted, certain, tested], Reached(new RetypedReferences(), doubted, certain, tested).Types);
        Assert.Equal([certain, tested], Reached(new RetypedReferences(doubted), doubted, certain, tested).Types);
        Assert.Equal([certain, doubted], Reached(new RetypedReferences(doubted), certain, doubted).Types);
        Assert.Equal([doubted], Reached(new RetypedReferences(doubted), doubted).Types);
        Assert.Throws<ArgumentNullException>("retypedReferences",
            () => new ReceiverFlowGraph(new Compatible(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), null!));
    }

    // A node past its number of bounds keeps the types that each of them requires. One bound that may stand for something the analysis
    // never saw makes the bound that is left one as well.
    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(ReceiverFlowGraph.MaximumBounds, false)]
    public void BoundsPastTheirNumberBecomeOneOfTheTypesTheyShare(int unfollowed, bool followed)
    {
        var graph = new ReceiverFlowGraph(new Compatible(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), new RetypedReferences());
        var key = new FlowNodeKey(FlowNodeKind.Parameter, "M", 0);
        var node = graph.Id(key);
        FlowBound Bound(int index) => new([Named("Own" + index), Holder], "test") { Followed = index != unfollowed };

        for (var index = 0; index < ReceiverFlowGraph.MaximumBounds; index++) graph.AddTop(node, Bound(index));
        Assert.Equal(ReceiverFlowGraph.MaximumBounds, graph.Value(key).Tops.Length);
        graph.AddTop(node, Bound(ReceiverFlowGraph.MaximumBounds));

        var left = Assert.Single(graph.Value(key).Tops);
        Assert.Equal([Holder], left.Types);
        Assert.Equal(followed, left.Followed);
    }

    // A cast the types' keys rule out fails without asking the classifier; one with an unbounded side is classified.
    [Fact]
    public void ACastTheKeysRuleOutIsNotClassified()
    {
        var (dog, cat, animal, parameter) = (Named("Dog"), Named("Cat"), Named("Animal"), Named("T"));
        var keys = new KeyTable(new()
        {
            [dog] = new("Dog", Set("Dog", "Animal"), false),
            [cat] = new("Cat", Set("Cat", "Animal"), false),
            [animal] = new("Animal", Set("Animal"), false),
            [parameter] = new("T", Set(), true),
        });
        var classifier = new Counting();
        var graph = new ReceiverFlowGraph(classifier, keys, new TypePairMemo(), new RetypedReferences());

        Assert.False(graph.Passes(dog, cat));
        Assert.Empty(classifier.Asked);
        Assert.True(graph.Passes(dog, animal));
        Assert.True(graph.Passes(parameter, cat));
        Assert.True(graph.Passes(cat, parameter));
        Assert.False(graph.Within(dog, new FlowBound([animal, cat], "test")));
        Assert.Equal([(dog, animal), (parameter, cat), (cat, parameter)], classifier.Asked);
    }

    // Graphs over one memo share their answers: a second graph answers the pairs the first answered, one the keys ruled
    // out as well as one the classifier related, without asking either.
    [Fact]
    public void AGraphOverAnotherGraphsMemoAnswersItsPairs()
    {
        var (dog, cat, animal) = (Named("Dog"), Named("Cat"), Named("Animal"));
        var keys = new KeyTable(new()
        {
            [dog] = new("Dog", Set("Dog", "Animal"), false),
            [cat] = new("Cat", Set("Cat", "Animal"), false),
            [animal] = new("Animal", Set("Animal"), false),
        });
        var classifier = new Counting();
        var memo = new TypePairMemo();
        var first = new ReceiverFlowGraph(classifier, keys, memo, new RetypedReferences());
        Assert.False(first.Passes(dog, cat));
        Assert.True(first.Passes(dog, animal));
        var resolved = keys.Resolved;

        var second = new ReceiverFlowGraph(classifier, keys, memo, new RetypedReferences());

        Assert.False(second.Passes(dog, cat));
        Assert.True(second.Within(dog, new FlowBound([animal], "test")));
        Assert.Equal([(dog, animal)], classifier.Asked);
        Assert.Equal(resolved, keys.Resolved);
    }

    private static CliTypeIdentity Named(string name) =>
        CliTypeIdentity.Named(new AssemblyIdentity("FlowGraph"), "Fixture", name, false);

    private static HashSet<string> Set(params string[] keys) => keys.ToHashSet(StringComparer.Ordinal);

    private sealed class KeyTable(Dictionary<CliTypeIdentity, TypeRelationshipKeys> keys) : ITypeRelationshipKeyResolver
    {
        public int Resolved { get; private set; }

        public TypeRelationshipKeys Resolve(CliTypeIdentity type)
        {
            Resolved++;
            return keys[type];
        }
    }

    private sealed class Counting : ITypeRelationshipClassifier
    {
        public List<(CliTypeIdentity, CliTypeIdentity)> Asked { get; } = [];

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Asked.Add((candidate, target));
            return new(TypeRelationshipCharacteristics.Hierarchy);
        }
    }

    private sealed class Compatible : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(TypeRelationshipCharacteristics.Hierarchy);
    }

    // Edges are equal only with the same target and the same casts in the same order; a set of a node's edges compares
    // targets only on a hash collision, which no test can arrange.
    [Fact]
    public void EdgesAreEqualByTargetAndCasts()
    {
        var comparer = ReceiverFlowGraph.EdgeComparer.Instance;
        var other = CliTypeIdentity.Named(new AssemblyIdentity("FlowGraph"), "Fixture", "Other", false);

        Assert.True(comparer.Equals((1, [Holder, other]), (1, [Holder, other])));
        Assert.False(comparer.Equals((1, [Holder]), (2, [Holder])));
        Assert.False(comparer.Equals((1, [Holder, other]), (1, [other, Holder])));
        Assert.Equal(comparer.GetHashCode((1, [Holder])), comparer.GetHashCode((1, [Holder])));
    }
}
