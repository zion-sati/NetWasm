// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A body finishes when it has no loops, or a reducible graph whose every loop the loop finish reader proves within its
// budget.
public sealed class FiniteBodyProverTests
{
    [Fact]
    public void BodyWithoutLoopsFinishesWithoutAskingTheReader()
    {
        Assert.True(Prover(new Unasked()).Finishes(Validated(new CilBuilder().Op(CilOperation.LoadInt32, 0).Return())));
    }

    [Fact]
    public void CountedLoopsFinish()
    {
        Assert.True(Prover().Finishes(Validated(new CilBuilder().Loop(0, static code => code.Loop(1, static code => code))
            .Loop(2, static code => code).Op(CilOperation.LoadInt32, 0).Return())));
    }

    [Fact]
    public void LoopThatMayNotEndDoesNotFinish()
    {
        Assert.False(Prover().Finishes(Validated(new CilBuilder().Loop(0, static code => code)
            .Label("test").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "test")
            .Op(CilOperation.LoadInt32, 0).Return())));
    }

    [Fact]
    public void IrreducibleGraphDoesNotFinish()
    {
        Assert.False(Prover(new Unasked()).Finishes(Validated(new CilBuilder().Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "b")
            .Label("a").Op(CilOperation.LoadInt32, 0).Op(CilOperation.Pop)
            .Label("b").Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "a")
            .Op(CilOperation.LoadInt32, 0).Return())));
    }

    [Fact]
    public void NestOverTheBudgetDoesNotFinish()
    {
        Assert.True(Prover().Finishes(Validated(LoopFinishReaderTests.Nest(LoopFinishReader.MaximumNestHeight))));
        Assert.False(Prover().Finishes(Validated(LoopFinishReaderTests.Nest(LoopFinishReader.MaximumNestHeight + 1))));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var reader = new Unasked();
        Assert.Throws<ArgumentNullException>(() => new FiniteBodyProver(null!, new LoopNestForestBuilder(), reader, new LoopMethodBuilder()));
        Assert.Throws<ArgumentNullException>(() => new FiniteBodyProver(dominance, null!, reader, new LoopMethodBuilder()));
        Assert.Throws<ArgumentNullException>(() => new FiniteBodyProver(dominance, new LoopNestForestBuilder(), null!, new LoopMethodBuilder()));
        Assert.Throws<ArgumentNullException>(() => new FiniteBodyProver(dominance, new LoopNestForestBuilder(), reader, null!));
        Assert.Throws<ArgumentNullException>(() => Prover().Finishes(null!));
    }

    private static FiniteBodyProver Prover(ILoopFinishReader? reader = null) =>
        new(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new LoopNestForestBuilder(),
            reader ?? new LoopFinishReaderFactory().Create(new LoopFinishReaderTests.Calls()), new LoopMethodBuilder());

    private static ValidatedControlFlowGraph Validated(CilBuilder code) => Validated(LoopFixture.Body(code));

    private static ValidatedControlFlowGraph Validated(CilMethodBody body) => LoopFixture.Validated(LoopFixture.Method(body));

    private sealed class Unasked : ILoopFinishReader
    {
        public IReadOnlyDictionary<int, LoopFinish> Read(LoopMethod method, ValidatedControlFlowGraph validated, LoopNestForest forest) =>
            throw new InvalidOperationException("The reader was asked.");
    }
}
