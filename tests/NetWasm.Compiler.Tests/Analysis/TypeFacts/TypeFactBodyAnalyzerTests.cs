// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class TypeFactBodyAnalyzerTests
{
    [Fact]
    public void ItReadsTheBodyWithItsStoresAndTypes()
    {
        var body = Body(Method("M", 1, 1), Argument(0, 0), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(2)), Row(CilOperation.Return, 0));
        var types = new Types();
        var facts = new TypeFactBodyAnalyzer(Graphs(), new Validator(), Origins(), types, new SoleStoreFinder(), new Copies()).Analyze(body);

        Assert.Same(body, facts.Body);
        Assert.Same(body, facts.Validated.Graph.MethodBody);
        Assert.Equal(0, facts.Origins.Producer(1, 0));
        Assert.Same(Types.Answer, facts.StaticTypes);
        Assert.Equal([KeyValuePair.Create(2, 1)], facts.SoleStores);
        Assert.Same(Copies.Answer, facts.ArgumentTypes);
        Assert.Empty(facts.StoredFacts);
    }

    [Fact]
    public void ItsServicesAndBodyAreRequired()
    {
        var (graphs, stacks, origins, types, stores, copies) =
            (Graphs(), new Validator(), Origins(), new Types(), new SoleStoreFinder(), new Copies());

        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(null!, stacks, origins, types, stores, copies));
        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(graphs, null!, origins, types, stores, copies));
        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(graphs, stacks, null!, types, stores, copies));
        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(graphs, stacks, origins, null!, stores, copies));
        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(graphs, stacks, origins, types, null!, copies));
        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(graphs, stacks, origins, types, stores, copies).Analyze(null!));
        Assert.Throws<ArgumentNullException>(() => new TypeFactBodyAnalyzer(graphs, stacks, origins, types, stores, null!));
    }

    private sealed class Types : IStaticReferenceTypeAnalyzer
    {
        internal static readonly ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>> Answer =
            ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty.Add(1, [Shape]);

        public ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>> Analyze(ValidatedControlFlowGraph controlFlow) => Answer;
    }

    private sealed class Copies : ICopyArgumentTypeReader
    {
        internal static readonly IReadOnlyDictionary<int, CliTypeIdentity> Answer = new Dictionary<int, CliTypeIdentity> { [0] = Square };

        public IReadOnlyDictionary<int, CliTypeIdentity> Read(CilMethodBody body) => Answer;
    }
}
