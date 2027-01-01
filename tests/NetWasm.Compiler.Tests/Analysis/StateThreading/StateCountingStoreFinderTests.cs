// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class StateCountingStoreFinderTests
{
    private static int[] Find(IntegerCode code) =>
        [.. new StateCountingStoreFinder(new CountingStoreFinder()).Find(code.Zeroed().Instructions).Order()];

    // Local 1 starts at 5 or at 6 and moves on by one: its store that counts is at 7.
    private static IntegerCode Counted() => Started().Ld(6).Store(1).Load(1).Ld(1).Op(CilOperation.Add).Store(1);

    private static IntegerCode Started() => new IntegerCode().Ld(5).Store(1);

    [Theory]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanSigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void ACounterOnlyComparedInOrderIsNoState(CilOperation compare)
    {
        Assert.Empty(Find(Counted().Load(1).Op(CilOperation.Nop).Ld(9).Op(compare).Op(CilOperation.Pop)));
        Assert.Equal([7], Find(Counted().Load(1).Ld(9).Op(compare).Load(1).Ld(9).Op(CilOperation.CompareEqual)));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfGreaterThanSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanSigned)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    public void NorIsOneThatOnlyBranchesInOrder(CilOperation branch)
    {
        Assert.Empty(Find(Counted().Load(1).Ld(9).Go(branch, "end").Label("end").Ld(0).Op(CilOperation.Pop)));
        Assert.Equal([7], Find(Counted().Load(1).Ld(9).Go(branch, "end").Load(1).Go(CilOperation.BranchIfTrue, "end")
            .Label("end").Ld(0).Op(CilOperation.Pop)));
    }

    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Subtract)]
    public void NorDoesASumNothingReadsTellItsNumbersApart(CilOperation operation) =>
        Assert.Empty(Find(Counted().Load(1).Ld(2).Op(operation).Op(CilOperation.Pop)));

    // Read in any other way, by a copy too, it may tell its numbers apart.
    [Fact]
    public void AnyOtherReadMayTellItsNumbersApart()
    {
        Assert.Equal([7], Find(Counted().Load(1).Store(0)));
        Assert.Equal([7], Find(Counted().Load(1).Ld(3).Op(CilOperation.Subtract).Store(0)));
        Assert.Equal([7], Find(Counted().Load(1).Arg(0).Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal([7], Find(Counted().Load(1).Ld(9).Op(CilOperation.Multiply).Op(CilOperation.Pop)));
        Assert.Equal([7], Find(Counted().Load(1).Ld(9).Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal([7], Find(Counted().Load(1)));
    }

    // Each local answers for itself.
    [Fact]
    public void OnlyTheLocalsThatCountAreAsked()
    {
        Assert.Empty(Find(Counted().Load(0).Op(CilOperation.StoreArgument, 0)));
        Assert.Empty(Find(new IntegerCode().Load(1).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal([15], Find(Counted().Arg(0).Store(2).Op(CilOperation.Nop).Op(CilOperation.Nop).Load(2).Ld(2).Op(CilOperation.Subtract).Store(2).Load(2).Go(CilOperation.BranchIfTrue, "end")
            .Label("end").Op(CilOperation.Nop)));
    }

    // One that only ever starts at one number tells it apart for its first round alone.
    [Fact]
    public void ACounterWithOneStartIsNoState()
    {
        IntegerCode Tested(IntegerCode start) => start.Load(1).Ld(1).Op(CilOperation.Subtract).Store(1).Load(1).Go(CilOperation.BranchIfFalse, "end")
            .Label("end").Op(CilOperation.Nop);

        Assert.Empty(Find(Tested(Started())));
        Assert.Empty(Find(Tested(Started().Ld(5).Op(CilOperation.Nop).Store(1))));
        // It starts at the zero every local does.
        Assert.Empty(Find(Tested(new IntegerCode())));
        Assert.Equal([7], Find(Tested(Started().Ld(-1).Store(1))));
        // Where it starts from isn't known.
        Assert.Equal([5], Find(Tested(new IntegerCode().Arg(0).Store(1))));
    }

    [Theory]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfTrue)]
    public void NorIsOneWithOneStartThatIsToldFromANumber(CilOperation test)
    {
        IntegerCode Tested(IntegerCode start)
        {
            var code = start.Load(1).Ld(1).Op(CilOperation.Subtract).Store(1).Load(1);
            if (test != CilOperation.BranchIfTrue) code.Ld(3);
            return (test == CilOperation.CompareEqual ? code.Op(test).Op(CilOperation.Pop) : code.Go(test, "end")).Label("end").Op(CilOperation.Nop);
        }

        Assert.Empty(Find(Tested(Started())));
        Assert.Equal([7], Find(Tested(Started().Ld(-1).Store(1))));
    }

    // What the loop computes from its counter folds where the counter's start is known.
    [Fact]
    public void ACounterTheLoopComputesWithIsAStateWhateverItsStart()
    {
        Assert.Equal([5], Find(Started().Load(1).Ld(1).Op(CilOperation.Add).Store(1).Load(1).Ld(10).Op(CilOperation.Add).Store(0)));
        Assert.Equal([5], Find(Started().Load(1).Ld(1).Op(CilOperation.Add).Store(1).Load(1).Arg(0).Op(CilOperation.CompareEqual)));
        Assert.Equal([5], Find(Started().Load(1).Ld(1).Op(CilOperation.Add).Store(1).Load(1).Ld(10)));
        Assert.Equal([5], Find(Started().Load(1).Ld(1).Op(CilOperation.Add).Store(1).Load(1)));
    }
}
