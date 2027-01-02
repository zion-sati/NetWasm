// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;
using static JoinedBodies;

public sealed class JoinedValueUseFinderTests
{
    private static readonly StackEffectResolver Effects = new(new OperandMethodResolver());
    private static readonly MethodInstanceModel Reads = Method(2, "Read", isStatic: true, Other, Pair) with
    {
        Signature = MethodSignatureModel.Create(Pair, [Pair]),
    };

    private readonly Carriers _carriers = new();

    private int FindLast(CilBuilder code, int limit = 100, params CilExceptionRegion[] regions) =>
        new JoinedValueUseFinder(Effects, _carriers).FindLast(Validated(Body(code, regions)), 5, limit);

    [Fact]
    public void TheLastUseOfALocalThatHoldsTheValueIsFound() =>
        Assert.Equal(7, FindLast(Joined().Local(CilOperation.StoreLocal, 0).Load(0).Op(CilOperation.Pop).Op(CilOperation.LoadNull)
            .Op(CilOperation.Pop).Return()));

    [Fact]
    public void ALocalThatHoldsAnotherValueSinceIsNoUse() =>
        Assert.Equal(5, FindLast(Joined().Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0)
            .Load(0).Op(CilOperation.Pop).Return()));

    [Fact]
    public void AnAddressOfTheLocalIsAUse() =>
        Assert.Equal(7, FindLast(Joined().Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Return()));

    [Fact]
    public void TheValueStaysOnTheStackAcrossABranch() =>
        Assert.Equal(7, FindLast(Joined().Op(CilOperation.Nop).Branch(CilOperation.Branch, "next").Label("next").Op(CilOperation.Pop).Return()));

    [Fact]
    public void TheValueStaysOnTheStackUnderAComparisonsBranch() =>
        Assert.Equal(8, FindLast(Joined().Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 2).Branch(CilOperation.BranchIfEqual, "next")
            .Label("next").Op(CilOperation.Pop).Return()));

    // The loop goes back to before the join, from where a path past it reads the local.
    [Fact]
    public void AUseReachedOnlyThroughCodeBeforeTheJoinIsNotFollowed() =>
        Assert.Equal(5, FindLast(new CilBuilder().Label("start").Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "past")
            .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join").Label("join").Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "start").Return().Label("past").Load(0).Op(CilOperation.Pop).Return()));

    // The values below the one an instruction takes stay where they are.
    [Fact]
    public void ValuesBesideItAreNot() =>
        Assert.Equal(8, FindLast(Joined().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Op(CilOperation.Nop).Op(CilOperation.Pop)
            .Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return()));

    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 6)]
    public void WhatACallMakesOfItCountsWhereItCarries(bool carries, int last)
    {
        _carriers.Carry = carries;

        Assert.Equal(last, FindLast(Joined().Op(CilOperation.Call, new CilOperand.MethodInstance(Reads)).Op(CilOperation.Pop).Return()));
    }

    // The second pass through the loop holds the value in the second local.
    [Fact]
    public void ALoopIsFollowedUntilNothingNewHoldsTheValue() =>
        Assert.Equal(12, FindLast(Joined().Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1)
            .Branch(CilOperation.Branch, "test").Label("start").Copy(0, 1).Label("test").Load(1).Branch(CilOperation.BranchIfFalse, "start").Return()));

    // The constructor may throw, and the block held the value until it stored a null.
    [Fact]
    public void AHandlerSeesWhatALocalHeldInItsBlock() =>
        Assert.Equal(12, FindLast(Joined().Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end")
            .Load(0).Op(CilOperation.Pop).Op(CilOperation.EndFinally).Label("end").Return(),
            regions: new CilExceptionRegion(CilExceptionRegionKind.Finally, 6, 5, 11, 3, null, null)));

    [Fact]
    public void BlocksPastTheLimitAreNotRead()
    {
        var code = () => Joined().Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "next").Label("next").Load(0).Op(CilOperation.Pop).Return();

        Assert.Equal(8, FindLast(code()));
        Assert.Equal(5, FindLast(code(), limit: 7));
    }

    // A block before the join is not part of the run, though the loop goes back to it.
    [Fact]
    public void BlocksBeforeTheJoinAreNotRead() =>
        Assert.Equal(5, new JoinedValueUseFinder(Effects, _carriers).FindLast(Validated(Body(new CilBuilder().Label("start").Load(0).Op(CilOperation.Pop)
            .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join").Op(CilOperation.Nop).Label("join").Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "start"))), 5, 100));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new JoinedValueUseFinder(null!, _carriers));
        Assert.Throws<ArgumentNullException>(() => new JoinedValueUseFinder(Effects, null!));
        Assert.Throws<ArgumentNullException>(() => new JoinedValueUseFinder(Effects, _carriers).FindLast(null!, 0, 0));
    }

    private sealed class Carriers : IValueCarrierClassifier
    {
        public bool Carry { get; set; }

        public bool Carries(CilInstruction instruction) => Carry;
    }
}
