// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

// A candidate stays only if every read follows its store: later in the store's block, or in a block the store's block
// dominates. Over the real graph builder and dominance analysis.
public sealed class RvaSpanDominanceProverTests
{
    private static readonly RvaSpanDefinition First = new(0, 1, Data);

    private readonly RvaSpanDominanceProver _prover = new(
        new ControlFlowGraphBuilderFactory().Create(), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));

    [Fact]
    public void RejectsMissingArguments()
    {
        var body = Body(code => code.AssignSpan().Return());
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());

        Assert.Throws<ArgumentNullException>(() => new RvaSpanDominanceProver(null!, dominance));
        Assert.Throws<ArgumentNullException>(() => new RvaSpanDominanceProver(graphs, null!));
        Assert.Throws<ArgumentNullException>(() => _prover.Prove(null!, Candidates()));
        Assert.Throws<ArgumentNullException>(() => _prover.Prove(body, null!));
    }

    [Fact]
    public void AReadLaterInTheStoresBlockIsKept()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());

        var proven = _prover.Prove(body, Candidates((0, First, [2])));

        Assert.Equal(First, proven.Definitions[0]);
        Assert.Equal([2], proven.Uses[0]);
    }

    [Fact]
    public void AReadAheadOfTheStoreInTheSameBlockIsRuledOut()
    {
        var body = Body(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).AssignSpan().Return());

        var proven = _prover.Prove(body, Candidates((0, new(2, 3, Data), [0])));

        Assert.Empty(proven.Definitions);
        Assert.Empty(proven.Uses);
    }

    [Fact]
    public void AReadInABlockTheStoresBlockDominatesIsKept()
    {
        var body = Body(code => code.AssignSpan().Branch(CilOperation.Branch, "next").Label("next").ReadSpanLength().Return());

        var proven = _prover.Prove(body, Candidates((0, First, [3])));

        Assert.Equal([3], proven.Uses[0]);
    }

    // The store sits on one path to the read, so the read can run without it.
    [Fact]
    public void AReadInABlockTheStoresBlockDoesNotDominateIsRuledOut()
    {
        var body = Body(code => code.Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)).Branch(CilOperation.BranchIfFalse, "join")
            .AssignSpan().Label("join").ReadSpanLength().Return());

        var proven = _prover.Prove(body, Candidates((0, new(2, 3, Data), [4])));

        Assert.Empty(proven.Definitions);
    }

    [Fact]
    public void AReadInUnreachableCodeIsRuledOut()
    {
        var body = Body(code => code.AssignSpan().Return().ReadSpanLength().Return());

        var proven = _prover.Prove(body, Candidates((0, First, [3])));

        Assert.Empty(proven.Definitions);
    }

    [Fact]
    public void OneReadAheadOfTheStoreRulesOutACandidateWhoseOtherReadFollowsIt()
    {
        var body = Body(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).AssignSpan().ReadSpanLength().Return());

        var proven = _prover.Prove(body, Candidates((0, new(2, 3, Data), [4, 0])));

        Assert.Empty(proven.Definitions);
    }

    [Fact]
    public void EachCandidateIsJudgedOnItsOwnReads()
    {
        var body = Body(code => code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .AssignSpan(0).ReadSpanLength(0).AssignSpan(1).Return(), Span, Span);

        var proven = _prover.Prove(body, Candidates((0, new(2, 3, Data), [4]), (1, new(7, 8, Data), [0])));

        Assert.Equal([0], proven.Definitions.Keys);
        Assert.Equal([4], proven.Uses[0]);
        Assert.Equal([0], proven.Uses.Keys);
    }
}
