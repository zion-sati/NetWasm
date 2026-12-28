// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class RemainderLimitReaderTests
{
    private const int LargestLength = int.MaxValue;

    // Local 0 is the counter, local 1 the end, and local 2 anything else.
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanSigned, 3L)]
    [InlineData(CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanSigned, 4L)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualSigned, 4L)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfNotEqual, null)]
    [InlineData(CilOperation.BranchIfNotEqual, CilOperation.BranchIfLessThanSigned, null)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, CilOperation.BranchIfLessThanSigned, null)]
    public void WhatTheWholeVectorsLeaveIsTheLimit(CilOperation wholeGoesOn, CilOperation goesOn, long? limit) =>
        Assert.Equal(limit, Read(Loops(wholeGoesOn: wholeGoesOn, goesOn: goesOn)));

    [Fact]
    public void AnArraysLengthIsAnEnd() => Assert.Equal(3, Read(Loops(end: Length)));

    [Fact]
    public void AnArgumentIsNotTheLocalOfItsNumber()
    {
        Assert.Equal(3, Read(Loops(end: Argument, between: static code => code.Op(CilOperation.LoadInt32, 9).Local(CilOperation.StoreLocal, 1))));
        Assert.Null(Read(Loops(end: Argument, between: static code => code.Op(CilOperation.LoadInt32, 9).Local(CilOperation.StoreArgument, 1))));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void AStoreToEitherBetweenTheLoopsLeavesNoLimit(int stored, bool known) => Assert.Equal(known ? 3L : null,
        Read(Loops(between: code => code.Op(CilOperation.LoadInt32, 9).Local(CilOperation.StoreLocal, stored))));

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void AVariableWhoseAddressIsTakenMayChangeUnseen(int taken, bool known) => Assert.Equal(known ? 3L : null,
        Read(Loops(before: code => code.Local(CilOperation.LoadLocalAddress, taken).Op(CilOperation.Pop))));

    [Fact]
    public void CodeThatBranchesInBetweenTheLoopsLeavesNoLimit()
    {
        Assert.Null(Read(Loops(
            before: static code => code.Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfTrue, "between"),
            between: static code => code.Label("between").Op(CilOperation.Nop))));
        Assert.Null(Read(Loops(before: static code => code.Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfTrue, "jump"))));
    }

    [Fact]
    public void AnotherBranchBetweenTheLoopsLeavesNoLimit() => Assert.Null(Read(Loops(
        between: static code => code.Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfTrue, "over").Op(CilOperation.Nop).Label("over"))));

    // `Vector<int>.Count` is worked out before the loops are read.
    [Fact]
    public void WhatDoesNothingInATestIsPassedOver()
    {
        Assert.Equal(3, Read(Loops(taken: static code => code.Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 4).Op(CilOperation.Nop))));
        Assert.Equal(3, Read(Loops(wholeEnd: static code => End(code.Op(CilOperation.Nop)))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void OnlyANumberTakenOffLeavesARest(int whole) => Assert.Null(Read(Loops(whole: whole)));

    [Fact]
    public void ANumberAddedLeavesNoRest() => Assert.Null(Read(Loops(combined: CilOperation.Add)));

    [Fact]
    public void ANumberFromElsewhereIsNotKnown() => Assert.Null(Read(Loops(taken: static code => code.Local(CilOperation.LoadLocal, 2))));

    [Fact]
    public void AnotherCounterOrEndLeavesNoLimit()
    {
        Assert.Null(Read(Loops(wholeCounter: 2)));
        Assert.Null(Read(Loops(end: Argument, wholeEnd: End)));
    }

    // An end the code works out may be another one at the second loop.
    [Fact]
    public void AnEndThatIsWorkedOutIsNotKnown() => Assert.Null(Read(Loops(end: static code => End(code).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add))));

    // The lowest int less 4 is close to the highest.
    [Theory]
    [InlineData(LargestLength - 4L, true)]
    [InlineData(LargestLength - 3L, false)]
    public void AnEndThatMayHaveWrappedLeavesNoLimit(long highest, bool known) => Assert.Equal(known ? 3L : null, Read(Loops(), highest));

    [Fact]
    public void NothingIsKnownOfCodeControlNeverReaches() => Assert.Null(Read(Loops(), highest: null));

    [Fact]
    public void AMethodThatStartsWithTheSecondLoopHasNoFirst()
    {
        var body = LoopFixture.Body(Second(new CilBuilder(), End, CilOperation.BranchIfLessThanSigned));

        Assert.Null(Read(body));
    }

    [Fact]
    public void ATestTooShortForTheFirstLoopsIsNone() => Assert.Null(Read(LoopFixture.Body(Second(
        new CilBuilder().Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfTrue, "jump"), End, CilOperation.BranchIfLessThanSigned))));

    private static CilBuilder End(CilBuilder code) => code.Local(CilOperation.LoadLocal, 1);

    private static CilBuilder Argument(CilBuilder code) => code.Local(CilOperation.LoadArgument, 1);

    private static CilBuilder Length(CilBuilder code) => code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadArrayLength).Op(CilOperation.ConvertInt32);

    // for (; local 0 <= end - 4; local 0 += 4); for (; local 0 < end; local 0++);
    private static CilMethodBody Loops(
        Func<CilBuilder, CilBuilder>? before = null, Func<CilBuilder, CilBuilder>? between = null, Func<CilBuilder, CilBuilder>? end = null,
        Func<CilBuilder, CilBuilder>? wholeEnd = null, Func<CilBuilder, CilBuilder>? taken = null, int wholeCounter = 0, int whole = 4,
        CilOperation combined = CilOperation.Subtract, CilOperation wholeGoesOn = CilOperation.BranchIfLessThanOrEqualSigned,
        CilOperation goesOn = CilOperation.BranchIfLessThanSigned)
    {
        end ??= End;
        taken ??= code => code.Op(CilOperation.LoadInt32, whole);
        var code = (before ?? Nothing)(new CilBuilder()).Branch(CilOperation.Branch, "whole test")
            .Label("whole").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 4).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("whole test").Local(CilOperation.LoadLocal, wholeCounter);
        taken((wholeEnd ?? end)(code)).Op(combined).Branch(wholeGoesOn, "whole");
        return LoopFixture.Body(Second((between ?? Nothing)(code), end, goesOn));
    }

    private static CilBuilder Nothing(CilBuilder code) => code;

    private static CilBuilder Second(CilBuilder code, Func<CilBuilder, CilBuilder> end, CilOperation goesOn) => end(code
            .Label("jump").Branch(CilOperation.Branch, "test")
            .Label("start").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("test").Local(CilOperation.LoadLocal, 0))
        .Branch(goesOn, "start").Op(CilOperation.LoadInt32, 0).Return();

    private static long? Read(CilMethodBody body, long? highest = LargestLength - 4L)
    {
        // The second loop's jump is the last one that does not depend on anything, and four instructions lie between it and the test.
        var jump = body.Instructions.Select(static (instruction, index) => (instruction, index)).Last(static pair => pair.instruction.Operation == CilOperation.Branch).index;
        return new RemainderLimitReader(body, new(() => new Highest(highest)), new NonFallthroughEntryFinder(), new AddressTakenVariableFinder()).Read(jump, jump + 5);
    }

    private sealed class Highest(long? value) : IComparedValueRanges
    {
        public (IntegerRange Left, IntegerRange Right)? Find(int index) => value is { } highest ? (IntegerRange.Int32, new(int.MinValue, highest)) : null;
    }
}
