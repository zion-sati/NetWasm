// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// Memory read as data gives the data references location its references, memory written as data takes what the
// location holds and is claimed, each once; a struct accessed as another that both hold references is left to the views.
public sealed class DataReferenceBridgesTests
{
    private static readonly AssemblyIdentity Assembly = new("Bridges");
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixtures", "Holder", false);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixtures", "Pair", true);
    private static readonly CliTypeIdentity Twin = CliTypeIdentity.Named(Assembly, "Fixtures", "Twin", true);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("byte", CliValueKind.I4, isValueType: true);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly FlowNodeKey PairField = new(FlowNodeKind.Field, "Pair.Item", 0);
    private static readonly FlowNodeKey TwinField = new(FlowNodeKind.Field, "Twin.Item", 0);
    private static readonly FlowNodeKey HolderField = new(FlowNodeKind.Field, "Holder.Item", 0);
    private static readonly FlowNodeKey Local = new(FlowNodeKind.Local, "M", 0);

    // A location read as bytes gives the data location what it holds; written as bytes, it takes what that holds and is
    // claimed by its declared type. A struct's fields do the same, and each bridge is made once.
    [Fact]
    public void LocationsAndStructFieldsAreBridgedOnceEachWay()
    {
        var (graph, bridges, claims) = Make();
        graph.AddTop(graph.Id(Local, Holder), FlowBound.Of(Holder, "local"));
        bridges.Retyped(new(new AddressMemory(Holder, Local), Byte, Write: false));
        bridges.Retyped(new(new AddressMemory(Holder, Local), Byte, Write: false));
        bridges.Retyped(new(new AddressMemory(Pair), Byte, Write: true));
        bridges.Retyped(new(new AddressMemory(Pair), Byte, Write: true));
        graph.Propagate();

        Assert.Equal(["local"], Causes(graph, PairField));
        Assert.Equal([(Holder, FlowNodeKey.DataReferences)], claims);
    }

    // Bytes accessed as a struct holding references: reading them gives its fields what the data location holds,
    // writing them gives the data location its fields. A block copy's location written takes the data too.
    [Fact]
    public void DataAccessedAsAStructBridgesTheStructsFields()
    {
        var (graph, bridges, claims) = Make();
        graph.AddTop(graph.Id(TwinField, Holder), FlowBound.Of(Holder, "twin"));
        bridges.Retyped(new(new AddressMemory(Byte), Twin, Write: true));
        bridges.Retyped(new(new AddressMemory(Byte), Pair, Write: false));
        bridges.Retyped(new(new AddressMemory(String, Local), null, Write: true, Block: true));
        graph.Propagate();

        Assert.Equal(["twin"], Causes(graph, PairField));
        Assert.Equal(["twin"], Causes(graph, Local));
        Assert.Equal([(Holder, FlowNodeKey.DataReferences), (String, FlowNodeKey.DataReferences)], claims);
    }

    // A struct accessed as another struct that both hold references is the views' (no bridge), unless a block copy
    // moved it; an element of an array of references read as data gives the location anything of its type, and one
    // written takes nothing.
    [Fact]
    public void ReferencePairsAreLeftToTheViewsAndElementsAreBounded()
    {
        var (graph, bridges, claims) = Make();
        graph.AddTop(graph.Id(TwinField, Holder), FlowBound.Of(Holder, "twin"));
        bridges.Retyped(new(new AddressMemory(Twin), Pair, Write: false));
        graph.Propagate();
        Assert.Empty(Causes(graph, FlowNodeKey.DataReferences));

        bridges.Retyped(new(new AddressMemory(String), null, Write: true, Block: true));
        bridges.Retyped(new(new AddressMemory(String), null, Write: false, Block: true));
        bridges.Retyped(new(new AddressMemory(Twin), null, Write: false, Block: true));
        graph.Propagate();

        Assert.Equal(["array element read as data", "twin"], Causes(graph, FlowNodeKey.DataReferences));
        Assert.Empty(claims);
    }

    [Fact]
    public void TheBridgesNeedTheirGraphLayoutsAndClaims()
    {
        var (graph, _, _) = Make();
        Assert.Throws<ArgumentNullException>(() => new DataReferenceBridges(null!, new Layouts(), static (_, _) => { }));
        Assert.Throws<ArgumentNullException>(() => new DataReferenceBridges(graph, null!, static (_, _) => { }));
        Assert.Throws<ArgumentNullException>(() => new DataReferenceBridges(graph, new Layouts(), null!));
    }

    private static string[] Causes(ReceiverFlowGraph graph, FlowNodeKey key) =>
        [.. graph.Value(key).Tops.Select(static top => top.Cause).Order(StringComparer.Ordinal)];

    private static (ReceiverFlowGraph, DataReferenceBridges, List<(CliTypeIdentity, FlowNodeKey)>) Make()
    {
        var graph = new ReceiverFlowGraph(new Compatible(), UnboundedTypeRelationshipKeys.Instance, new TypePairMemo(), new RetypedReferences());
        var claims = new List<(CliTypeIdentity, FlowNodeKey)>();
        return (graph, new DataReferenceBridges(graph, new Layouts(), (type, source) => claims.Add((type, source))), claims);
    }

    private sealed class Layouts : IReceiverFlowFieldLayouts
    {
        public ImmutableArray<(FlowNodeKey Node, CliTypeIdentity Type)> ReferenceFields(CliTypeIdentity type, bool statics = false) =>
            type == Pair ? [(PairField, Holder)]
            : type == Twin ? [(TwinField, Holder)]
            : type == Holder ? [(HolderField, String)]
            : [];
    }

    private sealed class Compatible : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(TypeRelationshipCharacteristics.Hierarchy);
    }
}
