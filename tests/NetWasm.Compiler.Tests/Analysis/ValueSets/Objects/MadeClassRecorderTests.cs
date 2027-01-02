// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Objects;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Objects;

public sealed class MadeClassRecorderTests
{
    private static readonly EntityKey LeafKey = new(new("Classes"), 0x02000003);
    private static readonly EntityKey NodeKey = new(new("Classes"), 0x02000002);
    private static readonly EntityKey ObjectKey = new(new("Classes"), 0x02000001);

    // Each type is told to the recorder of types, and a base class two types share is read once.
    [Fact]
    public void AnObjectIsOneOfEachOfItsBaseClasses()
    {
        var (types, chains, graph) = (new Recorded(), new Chains(), new ValueFlowGraph());
        var recorder = new MadeClassRecorder(types, chains, Lookups.Of(new HashSet<EntityKey> { LeafKey, NodeKey }), graph);

        recorder.Record(Node);
        Assert.Equal(("{}", "{1}", "{}"), Made());
        recorder.Record(Leaf);
        recorder.Record(Leaf);
        Assert.Equal(("{1}", "{1}", "{}"), Made());
        Assert.Equal([Node, Leaf, Leaf], types.Types);
        Assert.Equal([NodeKey, ObjectKey, LeafKey, NodeKey, LeafKey], chains.Read);

        (string, string, string) Made() => (Of(LeafKey), Of(NodeKey), Of(ObjectKey));
        string Of(EntityKey type) => graph.Values(ValueNodeKey.Made(type)).ToString();
    }

    [Fact]
    public void ItsCollaboratorsAreRequired()
    {
        var (types, chains, none, graph) = (new Recorded(), new Chains(), Lookups.Of(new HashSet<EntityKey>()), new ValueFlowGraph());
        Assert.Throws<ArgumentNullException>("types", () => new MadeClassRecorder(null!, chains, none, graph));
        Assert.Throws<ArgumentNullException>("chains", () => new MadeClassRecorder(types, null!, none, graph));
        Assert.Throws<ArgumentNullException>("constructed", () => new MadeClassRecorder(types, chains, null!, graph));
        Assert.Throws<ArgumentNullException>("graph", () => new MadeClassRecorder(types, chains, none, null!));
    }

    private sealed class Recorded : IMadeTypeRecorder
    {
        public List<CliTypeIdentity> Types { get; } = [];

        public void Record(CliTypeIdentity type) => Types.Add(type);
    }

    private sealed class Chains : IBaseTypeChainReader
    {
        public List<EntityKey> Read { get; } = [];

        IEnumerable<EntityKey> IBaseTypeChainReader.Read(CliTypeIdentity type)
        {
            EntityKey[] chain = type == Leaf ? [LeafKey, NodeKey, ObjectKey] : [NodeKey, ObjectKey];
            foreach (var key in chain)
            {
                Read.Add(key);
                yield return key;
            }
        }
    }
}
