// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class KnownLengthAnalyzerTests
{
    private static readonly AssemblyIdentity Fixture = new("KnownLengths");
    private static readonly MethodInstanceModel Length = new(
        new(new(Fixture, 0x06000002), new(Fixture, 0x02000001), "get_Length", false, MethodSignatureModel.Create(CliValueKind.I4), 1),
        CliTypeIdentity.Named(Fixture, "Fixture", "Text", false), [], MethodSignatureModel.Create(CliValueKind.I4));
    private readonly CilMethodBody _body = new(
        new(new(Fixture, 0x06000001), new(Fixture, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.I4), 1), 2,
        [CliValueKind.I4, CliValueKind.F8, CliValueKind.I8, CliValueKind.NativeInt, CliValueKind.ManagedReference, CliValueKind.I4],
        [
            new(0, 1, CilOperation.LoadString, new CilOperand.UserString("abc")),
            new(1, 2, CilOperation.CallVirtual, new CilOperand.MethodInstance(Length)),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
        ]);

    // Integer and reference locals are followed through their stores, unless their address is taken.
    [Fact]
    public void OnlyTheLocalsNothingElseWritesAreFollowed()
    {
        var stores = new Stores();

        Analyze(stores, taken: [5]);

        Assert.Equal([0, 2, 3, 4], stores.Followed!.Order());
    }

    [Fact]
    public void ALiteralsLengthIsReadWhereTheClassifierSaysACallReadsIt()
    {
        Assert.Equal(3, Analyze(new Stores(), taken: []).OnTopAt(2));
        Assert.Equal("abc", Analyze(new Stores(), taken: []).LiteralOnTopAt(1));
        Assert.Null(Analyze(new Stores(), taken: [], readsLength: false).OnTopAt(2));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var analyzer = new KnownLengthAnalyzer(new Validator(), new Stores(), new Taken([]), new Lengths(true));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(null!, Graph()));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(_body, null!));
    }

    private ControlFlowGraph Graph() => new ControlFlowGraphBuilderFactory().Create().Build(_body);

    private NetWasm.Compiler.Analysis.KnownLengths Analyze(Stores stores, int[] taken, bool readsLength = true) =>
        new KnownLengthAnalyzer(new Validator(), stores, new Taken(taken), new Lengths(readsLength)).Analyze(_body, Graph());

    private sealed class Validator : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
            {
                [0] = [],
                [1] = [CliValueKind.ManagedReference],
                [2] = [CliValueKind.I4],
            }.ToImmutableDictionary();
            return new(graph, stacks, stacks);
        }
    }

    private sealed class Stores : IReachingStores
    {
        public IReadOnlySet<int>? Followed { get; private set; }

        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots)
        {
            Followed = slots;
            return null;
        }
    }

    private sealed class Taken(int[] locals) : IAddressTakenLocalFinder
    {
        public IReadOnlySet<int> Find(CilMethodBody body) => locals.ToHashSet();
    }

    private sealed class Lengths(bool reads) : IStringLengthCallClassifier
    {
        public bool Classify(CilInstruction instruction) => reads && instruction.Operation == CilOperation.CallVirtual;
    }
}
