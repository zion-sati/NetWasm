// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.OrdinalLiteralFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// Where a comparison's literal is: right before the call or the comparison constant, or, on the left, right before a load
// of an argument or a local; two literals and anything else leave the comparison alone.
public sealed class OrdinalLiteralSiteFinderTests
{
    private static readonly OrdinalLiteralCallForm Plain = new(7, 9, false, false);
    private static readonly OrdinalLiteralCallForm Ordinal = new(7, null, true, false);
    private static readonly string TooLong = new('x', 17);

    private readonly OrdinalLiteralSiteFinder _finder = new();

    [Fact]
    public void ALiteralRightBeforeTheCallIsOnTheRightWithTheRightComparison() =>
        Assert.Equal(new OrdinalLiteralSite(1, 7, true), Find(Plain, Argument(), Literal("ab")));

    [Fact]
    public void ALiteralOfSixteenCharsIsTaken() =>
        Assert.Equal(new OrdinalLiteralSite(1, 7, true), Find(Plain, Argument(), Literal(new string('x', 16))));

    [Theory]
    [InlineData(CilOperation.LoadString)]
    [InlineData(CilOperation.LoadNull)]
    public void ALiteralAfterAnotherConstantStaysForConstantFolding(CilOperation constant) =>
        Assert.Null(Find(Plain, Op(constant, constant == CilOperation.LoadString ? new CilOperand.UserString("a") : null), Literal("ab")));

    [Fact]
    public void ALiteralBeforeTheComparisonConstantIsOnTheRight() =>
        Assert.Equal(new OrdinalLiteralSite(1, 7, true), Find(Ordinal, Argument(), Literal("ab"), Int32(4)));

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void AComparisonOtherThanOrdinalIsNotTaken(int comparison) =>
        Assert.Null(Find(Ordinal, Argument(), Literal("ab"), Int32(comparison)));

    [Fact]
    public void AnOrdinalCallWithoutAComparisonConstantIsNotTaken() =>
        Assert.Null(Find(Ordinal, Argument(), Literal("ab"), Argument()));

    [Theory]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadLocal)]
    public void ALiteralBeforeALoadIsOnTheLeftWithTheLeftComparison(CilOperation load) =>
        Assert.Equal(new OrdinalLiteralSite(0, 9, false), Find(Plain, Literal("ab"), Op(load, new CilOperand.Index(0))));

    [Fact]
    public void ALiteralBeforeAnotherInstructionIsNotTaken() =>
        Assert.Null(Find(Plain, Literal("ab"), Op(CilOperation.Nop)));

    [Fact]
    public void ALeftLiteralIsNotTakenWhereOrderMatters() =>
        Assert.Null(Find(new OrdinalLiteralCallForm(7, null, false, false), Literal("ab"), Argument()));

    [Fact]
    public void ALoadWithoutALiteralBeforeItIsNotTaken() =>
        Assert.Null(Find(Plain, Argument(), Argument()));

    [Fact]
    public void ALiteralOfMoreThanSixteenCharsIsNotTaken()
    {
        Assert.Null(Find(Plain, Argument(), Literal(TooLong)));
        Assert.Null(Find(Plain, Literal(TooLong), Argument()));
    }

    // The call needs room for the literal and a string before it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACallWithNoRoomForTheLiteralIsNotTaken(bool ordinal) =>
        Assert.Null(ordinal ? Find(Ordinal, Int32(4)) : Find(Plain, Literal("ab")));

    // The call is the last instruction given.
    private OrdinalLiteralSite? Find(OrdinalLiteralCallForm form, params CilInstruction[] before)
    {
        var instructions = Instructions([.. before, Call(Method("op_Equality", true, []))]);
        return _finder.Find(instructions, instructions.Length - 1, form);
    }
}
