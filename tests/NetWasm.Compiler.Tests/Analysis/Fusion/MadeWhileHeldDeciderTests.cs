// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Local 0 is given a new object, and local 1 holds null or that object. Each body goes back to make another.
public sealed class MadeWhileHeldDeciderTests
{
    private static readonly MadeWhileHeldDecider Decider = new();

    private static CilBuilder Start() => Clear(new CilBuilder()).Label("again").New(0);

    private static CilBuilder Clear(CilBuilder code) => code.Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1);

    private static CilBuilder Again(CilBuilder code) => code.Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "again").Return();

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, int start, int handler, int end, int? filter = null) =>
        new(kind, start, (filter ?? handler) - start, handler, end - handler,
            kind == CilExceptionRegionKind.Catch ? PairKey : null, filter);

    private static bool Decide(CilBuilder code, params CilExceptionRegion[] regions)
    {
        var body = Body(code, regions);
        var local = Assert.Single(new NullOrObjectLocalReader(new NonFallthroughEntryFinder(), new LocalUseReader(), new Constructions()).Read(body));
        return Decider.IsMadeWhileHeld(new ControlFlowGraphBuilderFactory().Create().Build(body), local);
    }

    [Fact]
    public void AnObjectMadeOnceIsMadeWhileNothingIsHeld() => Assert.False(Decide(Start().Copy(0, 1).Return()));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNextIsMadeWhileTheOneBeforeIsHeldUnlessItWasCleared(bool cleared)
    {
        var code = Start().Copy(0, 1);

        Assert.Equal(!cleared, Decide(Again(cleared ? Clear(code) : code)));
    }

    // held = made; made = new(): in one block, with no branch between them.
    [Fact]
    public void WhatTheBlockItselfStoredIsHeld() =>
        Assert.True(Decide(Again(Clear(new CilBuilder()).Branch(CilOperation.Branch, "in").Label("again").Copy(0, 1).Label("in2").New(0)
            .Branch(CilOperation.Branch, "out").Label("in").Label("out"))));

    // try { held = made; other = new(); held = null; } catch { }: what throws between the two leaves the object held.
    [Fact]
    public void AHandlerStartsWithWhatWasHeldAtAnyTimeInItsBlock()
    {
        // 0 clear, 2 new, 4 copy, 6 new, 8 clear, 10 leave, 11 pop, 12 leave, 13 end.
        var code = Again(Clear(Start().Copy(0, 1).New(2)).Branch(CilOperation.Leave, "end").Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end"));

        Assert.True(Decide(code, Region(CilExceptionRegionKind.Catch, 4, 11, 13)));
    }

    // The same, with the clear ahead of the block that may throw.
    [Fact]
    public void AHandlerOfABlockThatHoldsNothingStartsWithNothing()
    {
        // 0 clear, 2 new, 4 copy, 6 clear, 8 nop, 9 new, 11 leave, 12 pop, 13 leave, 14 end.
        var code = Again(Clear(Start().Copy(0, 1)).Op(CilOperation.Nop).New(2).Branch(CilOperation.Leave, "end")
            .Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end"));

        Assert.False(Decide(code, Region(CilExceptionRegionKind.Catch, 9, 12, 14)));
    }

    // try { } finally { held = made; }: the leave goes on with what the finally stored.
    [Fact]
    public void ALeaveGoesOnWithWhatItsFinallyStored()
    {
        // 0 clear, 2 new, 4 leave, 5 copy, 7 endfinally, 8 end.
        var code = Again(Start().Branch(CilOperation.Leave, "end").Copy(0, 1).Op(CilOperation.EndFinally).Label("end"));

        Assert.True(Decide(code, Region(CilExceptionRegionKind.Finally, 4, 5, 8)));
    }

    // catch when (Holds(held = made)): the handler starts with what its filter stored, or found.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACatchStartsWithWhatItsFilterStored(bool stores)
    {
        // 0 clear, 2 new, 4 leave, 5 pop, 6 copy or two nops, 8 load, 9 endfilter, 10 pop, 11 leave, 12 end, 14 copy past the loop.
        var filter = Start().Branch(CilOperation.Leave, "end").Op(CilOperation.Pop);
        filter = stores ? filter.Copy(0, 1) : filter.Op(CilOperation.Nop).Op(CilOperation.Nop);
        var code = filter.Op(CilOperation.LoadInt32, 1).Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end")
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "again").Copy(0, 1).Return();

        Assert.Equal(stores, Decide(code, Region(CilExceptionRegionKind.Filter, 4, 10, 12, filter: 5)));
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var body = Body(new CilBuilder().Return());
        Assert.Throws<ArgumentNullException>("graph", () => Decider.IsMadeWhileHeld(null!, new(0, 0, Pair, 0, [], [], [], [])));
        Assert.Throws<ArgumentNullException>("local", () => Decider.IsMadeWhileHeld(new ControlFlowGraphBuilderFactory().Create().Build(body), null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }
}
