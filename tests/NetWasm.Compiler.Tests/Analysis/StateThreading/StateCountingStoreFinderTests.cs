// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class StateCountingStoreFinderTests
{
    private static int[] Find(IntegerCode code) =>
        [.. new StateCountingStoreFinder(new CountingStoreFinder()).Find(code.Zeroed().Instructions).Order()];

    // Local 1 moved on by one: its store is at 3.
    private static IntegerCode Counted() => new IntegerCode().Load(1).Ld(1).Op(CilOperation.Add).Store(1);

    [Theory]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanSigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void ACounterOnlyComparedInOrderIsNoState(CilOperation compare)
    {
        Assert.Empty(Find(Counted().Load(1).Op(CilOperation.Nop).Ld(9).Op(compare).Op(CilOperation.Pop)));
        Assert.Equal([3], Find(Counted().Load(1).Ld(9).Op(compare).Load(1).Ld(9).Op(CilOperation.CompareEqual)));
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
        Assert.Equal([3], Find(Counted().Load(1).Ld(9).Go(branch, "end").Load(1).Go(CilOperation.BranchIfTrue, "end")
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
        Assert.Equal([3], Find(Counted().Load(1).Store(0)));
        Assert.Equal([3], Find(Counted().Load(1).Ld(3).Op(CilOperation.Subtract).Store(0)));
        Assert.Equal([3], Find(Counted().Load(1).Arg(0).Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal([3], Find(Counted().Load(1).Ld(9).Op(CilOperation.Multiply).Op(CilOperation.Pop)));
        Assert.Equal([3], Find(Counted().Load(1).Ld(9).Op(CilOperation.CompareLessThanSigned)));
        Assert.Equal([3], Find(Counted().Load(1)));
    }

    // Each local answers for itself.
    [Fact]
    public void OnlyTheLocalsThatCountAreAsked()
    {
        Assert.Empty(Find(Counted().Load(0).Op(CilOperation.StoreArgument, 0)));
        Assert.Empty(Find(new IntegerCode().Load(1).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal([7], Find(Counted().Load(2).Ld(2).Op(CilOperation.Subtract).Store(2).Load(2).Go(CilOperation.BranchIfTrue, "end")
            .Label("end").Op(CilOperation.Nop)));
    }
}
