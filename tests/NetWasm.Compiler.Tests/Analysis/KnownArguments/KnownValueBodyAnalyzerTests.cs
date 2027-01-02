// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownValueBodyAnalyzerTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 1, 3, returns: false);

    // Argument 0 is only loaded, 1 is stored, 2 has its address taken; 3 is not followed.
    private static readonly CilMethodBody Mixed = Body(Owner,
        Argument(0, 0), Row(CilOperation.Pop, 1),
        Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(1)),
        Argument(1, 0), Row(CilOperation.Pop, 1),
        Row(CilOperation.LoadArgumentAddress, 0, new CilOperand.Index(2)), Row(CilOperation.Pop, 1),
        Argument(2, 0), Row(CilOperation.Pop, 1),
        Argument(3, 0), Row(CilOperation.Pop, 1),
        Row(CilOperation.Return, 0));

    // A load of an argument the body never stores reads its value on entry with no flow run; a stored one reads what the
    // flow finds for the stored arguments alone; one whose address is taken, or that is not followed, reads none.
    [Fact]
    public void EachLoadReadsTheDefinitionsOfItsArgument()
    {
        var stores = new Stores(new Dictionary<int, ImmutableArray<int>> { [4] = [3] });

        var analyzed = new KnownValueBodyAnalyzer(Graphs(), new Validator(), Origins(), stores, StoredSlots.Arguments).Analyze(Mixed, [0, 1, 2]);

        Assert.Equal([1], stores.Asked);
        Assert.Equal([ReachingStores.Entry], analyzed.DefinitionsOf(0));
        Assert.True(analyzed.ReadsEntryValue(0));
        Assert.Equal([3], analyzed.DefinitionsOf(4));
        Assert.False(analyzed.ReadsEntryValue(4));
        Assert.Empty(analyzed.DefinitionsOf(8));
        Assert.False(analyzed.ReadsEntryValue(8));
        Assert.Empty(analyzed.DefinitionsOf(10));
        Assert.Same(Mixed, analyzed.Body);
        Assert.Same(analyzed.Validated.Graph.MethodBody, Mixed);
    }

    // A body too large for the flow leaves the loads of its stored arguments reading none, and the rest as they are; with
    // no stored argument followed, the flow is not run.
    [Fact]
    public void AStoredArgumentTheFlowCannotFollowReadsNothing()
    {
        var tooLarge = new Stores(null);
        var none = new Stores(null);

        var analyzed = new KnownValueBodyAnalyzer(Graphs(), new Validator(), Origins(), tooLarge, StoredSlots.Arguments).Analyze(Mixed, [0, 1]);
        new KnownValueBodyAnalyzer(Graphs(), new Validator(), Origins(), none, StoredSlots.Arguments).Analyze(Mixed, [0, 2, 3]);

        Assert.Empty(analyzed.DefinitionsOf(4));
        Assert.Equal([ReachingStores.Entry], analyzed.DefinitionsOf(0));
        Assert.Empty(none.Asked);
    }

    // Locals are followed as arguments are, but have no value on entry: a load no store reaches, or of a local never
    // stored, reads none, and an argument's load is not followed.
    [Fact]
    public void ALoadOfALocalReadsItsStores()
    {
        var body = Body(Owner,
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(1)), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(2)),
            Row(CilOperation.LoadLocalAddress, 0, new CilOperand.Index(2)), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(2)), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        var analyzed = new KnownValueBodyAnalyzer(Graphs(), new Validator(), Origins(),
            new ReachingStores(StoredSlots.Locals), StoredSlots.Locals).Analyze(body, [0, 1, 2]);

        Assert.Empty(analyzed.DefinitionsOf(0));
        Assert.Equal([3], analyzed.DefinitionsOf(4));
        Assert.Empty(analyzed.DefinitionsOf(6));
        Assert.Empty(analyzed.DefinitionsOf(12));
        Assert.Empty(analyzed.DefinitionsOf(14));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var graphs = Graphs();
        var stacks = new Validator();
        var origins = Origins();
        var stores = new Stores(null);
        var (validated, producers) = Analyze(Mixed);

        Assert.Throws<ArgumentNullException>(() => new KnownValueBodyAnalyzer(null!, stacks, origins, stores, StoredSlots.Arguments));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBodyAnalyzer(graphs, null!, origins, stores, StoredSlots.Arguments));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBodyAnalyzer(graphs, stacks, null!, stores, StoredSlots.Arguments));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBodyAnalyzer(graphs, stacks, origins, null!, StoredSlots.Arguments));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBodyAnalyzer(graphs, stacks, origins, stores, null!));
        Assert.Throws<ArgumentNullException>(() => Analyzer().Analyze(null!, []));
        Assert.Throws<ArgumentNullException>(() => Analyzer().Analyze(Mixed, null!));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBody(null!, validated, producers, new Dictionary<int, ImmutableArray<int>>()));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBody(Mixed, null!, producers, new Dictionary<int, ImmutableArray<int>>()));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBody(Mixed, validated, null!, new Dictionary<int, ImmutableArray<int>>()));
        Assert.Throws<ArgumentNullException>(() => new KnownValueBody(Mixed, validated, producers, null!));
    }

    // Answers every question with the definitions given, and records the slots it was asked about.
    private sealed class Stores(IReadOnlyDictionary<int, ImmutableArray<int>>? definitions) : IReachingStores
    {
        internal List<int> Asked { get; } = [];

        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots)
        {
            Asked.AddRange(slots.Order());
            return definitions;
        }
    }
}
