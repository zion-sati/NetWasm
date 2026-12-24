// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.LoopInvariantFields;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

namespace NetWasm.Compiler.Tests.Analysis.LoopInvariantFields;

public sealed class LoopPreheaderReaderTests
{
    // br header; body: nop; header: ldarg.0; brtrue body; ret
    [Fact]
    public void TheBlockThatJumpsToTheHeaderIsThePreheader()
    {
        var graph = Graph(code => code.Op(CilOperation.Nop).Branch(CilOperation.Branch, "header")
            .Label("body").Op(CilOperation.Nop)
            .Label("header").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "body").Return());

        var preheader = new LoopPreheaderReader().Read(graph, Loop(graph));

        Assert.Same(graph.Entry, preheader);
    }

    [Fact]
    public void ALoopTheMethodStartsWithHasNone() => Assert.Null(Read(code =>
        code.Label("header").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "header").Return()));

    // The one block that jumps to the loop never runs.
    [Fact]
    public void ALoopTheMethodStartsWithHasNoneWhereDeadCodeJumpsToIt()
    {
        var graph = Graph(code => code.Label("header").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "header").Return()
            .Branch(CilOperation.Branch, "header"));

        Assert.Null(new LoopPreheaderReader().Read(graph, [graph.Entry.Index]));
    }

    [Fact]
    public void TwoEntriesAreNoPreheader() => Assert.Null(Read(code =>
        code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "second").Branch(CilOperation.Branch, "header")
            .Label("second").Branch(CilOperation.Branch, "header")
            .Label("header").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "header").Return()));

    // The entry goes past the loop too.
    [Fact]
    public void AnEntryThatAlsoGoesElsewhereIsNoPreheader() => Assert.Null(Read(code =>
        code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "exit")
            .Label("header").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "header")
            .Label("exit").Return()));

    [Fact]
    public void AnEntryThatFallsIntoTheLoopHasNoJumpToHoistBefore() => Assert.Null(Read(code =>
        code.Op(CilOperation.Nop).Label("header").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "header").Return()));

    // Entered at both of its blocks.
    [Fact]
    public void ACycleWithTwoHeadersHasNone()
    {
        var graph = Graph(code => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "second")
            .Label("first").Op(CilOperation.Nop).Label("second").Branch(CilOperation.Branch, "first"));

        Assert.Null(new LoopPreheaderReader().Read(graph, [.. graph.Blocks.Skip(1).Select(block => block.Index)]));
    }

    [Fact]
    public void AGraphAndALoopAreRequired()
    {
        var reader = new LoopPreheaderReader();

        Assert.Throws<ArgumentNullException>("graph", () => reader.Read(null!, []));
        Assert.Throws<ArgumentNullException>("loop", () => reader.Read(Graph(code => code.Return()), null!));
    }

    private static BasicBlock? Read(Func<CilBuilder, CilBuilder> write)
    {
        var graph = Graph(write);
        return new LoopPreheaderReader().Read(graph, Loop(graph));
    }

    private static ImmutableHashSet<int> Loop(ControlFlowGraph graph) => Assert.Single(
        new ControlFlowGraphAnalyzerFactory().Create().Analyze(graph, graph.Entry.Index, graph.ReachableBlocks).NaturalLoops);

    private static ControlFlowGraph Graph(Func<CilBuilder, CilBuilder> write) =>
        new ControlFlowGraphBuilderFactory().Create().Build(IdempotentLoopFixture.Body(write));
}
