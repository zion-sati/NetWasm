// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DelegateTargets;

using static DelegateTargetTestKit;

// The target of a known delegate that a loop loads is loaded once, on entry, with every load of it into that local gone; a load
// no loop repeats, or into a local some path reads first, stays.
public sealed class DelegateTargetHoisterTests
{
    private static readonly KnownArgument First = new(0, Delegate());
    private const string Entry = "LoadArgument:0 LoadField StoreLocal:1 ";

    [Fact]
    public void ALoopsLoadMovesToTheEntry()
    {
        var body = Body(static code => code.Label("loop").Load(0, 1).Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "loop")
            .Return(), First);

        Assert.Equal(Entry + "LoadLocal:1 BranchIfTrue>3 Return", Render(Hoister().Rewrite(body)));
    }

    // The second load, past the loop, goes with the first: the local holds the target already.
    [Fact]
    public void EveryLoadOfTheLocalGoes()
    {
        var body = Body(static code => code.Label("loop").Load(0, 1).Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "loop")
            .Load(0, 1).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return(), First);

        Assert.Equal(Entry + "LoadLocal:1 BranchIfTrue>3 LoadLocal:1 Pop Return", Render(Hoister().Rewrite(body)));
    }

    // Nops inside the load do not go to the entry, and a second local keeps its load, which no loop repeats.
    [Fact]
    public void OnlyTheLoopsLocalMoves()
    {
        var body = Body(static code => code.Load(0, 2).Label("loop").Local(CilOperation.LoadArgument, 0).Op(CilOperation.Nop)
            .Op(CilOperation.LoadField, new CilOperand.Entity(Target)).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "loop").Local(CilOperation.LoadLocal, 2).Op(CilOperation.Pop).Return(), First);

        Assert.Equal(Entry + "LoadArgument:0 LoadField StoreLocal:2 LoadLocal:1 BranchIfTrue>6 LoadLocal:2 Pop Return",
            Render(Hoister().Rewrite(body)));
    }

    public static TheoryData<string> Kept() => [.. KeptBodies.Keys];

    [Theory]
    [MemberData(nameof(Kept))]
    public void OtherwiseTheBodyStays(string shape)
    {
        var body = KeptBodies[shape];

        Assert.Same(body, Hoister().Rewrite(body));
    }

    [Fact]
    public void TurnedOffItLooksForNothing()
    {
        var body = Body(static code => code.Label("loop").Load(0, 1).Branch(CilOperation.Branch, "loop"), First);

        Assert.Same(body, new DelegateTargetHoister(Finder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), false).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new DelegateTargetHoister(null!, new CilSlotLivenessAnalyzer(new SlotAccessReader()), true));
        Assert.Throws<ArgumentNullException>(() => new DelegateTargetHoister(Finder(), null!, true));
        Assert.Throws<ArgumentNullException>(() => Hoister().Rewrite(null!));
    }

    private static readonly Dictionary<string, CilMethodBody> KeptBodies = new()
    {
        ["no loop"] = Body(static code => code.Load(0, 1).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return(), First),
        ["the loop starts after the load"] = Body(static code => code.Load(0, 1).Label("loop").Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "loop").Return(), First),
        ["a read before the first load"] = Body(static code => code.Label("loop").Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Load(0, 1).Branch(CilOperation.Branch, "loop"), First),
        ["no known delegate"] = Body(static code => code.Label("loop").Load(0, 1).Branch(CilOperation.Branch, "loop")),
        ["a protected region"] = Body(static code => code.Label("loop").Load(0, 1).Branch(CilOperation.Branch, "loop"), First) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 3, 3, 1, null, null)],
        },
    };

    private static DelegateTargetHoister Hoister() => new(Finder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), true);
}
