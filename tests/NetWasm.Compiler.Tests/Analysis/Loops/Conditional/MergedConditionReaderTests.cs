// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

public sealed class MergedConditionReaderTests
{
    private readonly MergedConditionReader _reader = new(new ComparisonTestReader(), new Next());

    // x > 3 is written `x 3 >`, a comparison with zero turns it around as `!` and keeps it as `true`. The loop's step is where
    // the branch goes, so an iteration matches where it is not taken.
    [Theory]
    [InlineData("x 3 >", CilOperation.BranchIfFalse, "Greater 0..2")]
    [InlineData("x 3 >", CilOperation.BranchIfTrue, "LessOrEqual or NaN 0..2")]
    [InlineData("x 3 > !", CilOperation.BranchIfTrue, "Greater 0..2")]
    [InlineData("x 3 > ! x 9 < ! |", CilOperation.BranchIfTrue, "Greater 0..2, Less 5..7")]
    [InlineData("x 3 > nop x 9 < &", CilOperation.BranchIfFalse, "Greater 0..2, Less 4..6")]
    [InlineData("x 3 > ! x 9 < ! | nop", CilOperation.BranchIfTrue, "Greater 0..2, Less 5..7")]
    [InlineData("x 3 > ! x 9 < ! | true x 5 = |", CilOperation.BranchIfTrue, "Greater 0..2, Less 5..7, NotEqual or NaN 13..15")]
    [InlineData("x 3 > ! x 9 < ! | ! x 5 = &", CilOperation.BranchIfFalse, "Greater 0..2, Less 5..7, Equal 13..15")]
    [InlineData("x 3 > x 9 < | !", CilOperation.BranchIfFalse, "LessOrEqual or NaN 0..2, GreaterOrEqual or NaN 3..5")]
    [InlineData("x 3 >un x 9 <un |", CilOperation.BranchIfTrue, "LessOrEqual unsigned 0..2, GreaterOrEqual unsigned 3..5")]
    // The bits and a check in front of a comparison are part of what it compares.
    [InlineData("x 1 & 0 = x 3 > ! |", CilOperation.BranchIfTrue, "NotEqual or NaN 0..4, Greater 5..7")]
    [InlineData("x 7 check x 3 > ! x 9 < ! |", CilOperation.BranchIfTrue, "Greater 0..5, Less 8..10")]
    // Any of the conditions, or a mixture, is no list of conditions that all hold.
    [InlineData("x 3 > x 9 < |", CilOperation.BranchIfFalse, "the next reader's")]
    [InlineData("x 3 > x 9 < &", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3 > x 9 < & x 5 = |", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 5 = x 3 > x 9 < | &", CilOperation.BranchIfFalse, "the next reader's")]
    // Not comparisons, or not only.
    [InlineData("x", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3 > x", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3 > x 9 <", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3 > |", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3 > 0 >", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3 > 1 =", CilOperation.BranchIfTrue, "the next reader's")]
    [InlineData("x 3", CilOperation.BranchIfGreaterThanSigned, "the next reader's")]
    public void AMergedConditionIsTheComparisonsThatAllHold(string code, CilOperation branch, string expected)
    {
        CilInstruction[] body = [.. code.Split(' ').SelectMany(Written), To(branch, Step)];

        var read = _reader.Read(body, 0, new LoopGuard(body.Length - 1, Taken: false));

        Assert.Equal(expected, string.Join(", ", read.Select(Shown)));
    }

    // A search leaves by its branch, so a match takes it.
    [Fact]
    public void AMatchMayTakeTheBranch()
    {
        CilInstruction[] body = [I(CilOperation.Nop), .. "x 3 > x 9 < &".Split(' ').SelectMany(Written), To(CilOperation.BranchIfTrue, Step)];

        Assert.Equal("Greater 1..3, Less 4..6", string.Join(", ", _reader.Read(body, 1, new LoopGuard(body.Length - 1, Taken: true)).Select(Shown)));
    }

    private static CilInstruction[] Written(string word) => word switch
    {
        "x" => [Local(1)],
        ">" => [I(CilOperation.CompareGreaterThanSigned)],
        "<" => [I(CilOperation.CompareLessThanSigned)],
        ">un" => [I(CilOperation.CompareGreaterThanUnsigned)],
        "<un" => [I(CilOperation.CompareLessThanUnsigned)],
        "=" => [I(CilOperation.CompareEqual)],
        "!" => [Int(0), I(CilOperation.CompareEqual)],
        "true" => [Int(0), I(CilOperation.CompareGreaterThanUnsigned)],
        "|" => [I(CilOperation.BitwiseOr)],
        "&" => [I(CilOperation.BitwiseAnd)],
        "nop" => [I(CilOperation.Nop)],
        "check" => [To(CilOperation.BranchIfLessThanUnsigned, 4)],
        _ => [Int(int.Parse(word, CultureInfo.InvariantCulture))],
    };

    private static string Shown(GuardComparison comparison)
    {
        if (comparison == Next.Answer) return "the next reader's";
        Assert.False(comparison.AgainstZero);
        var unsigned = comparison.Test.UnsignedIntegers;
        return comparison.Test.Relation + (unsigned ? " unsigned" : comparison.Test.Unordered ? " or NaN" : "") + $" {comparison.Start}..{comparison.End}";
    }

    private sealed class Next : IGuardComparisonReader
    {
        public static readonly GuardComparison Answer = new(default, 0, 0, AgainstZero: true);

        public IReadOnlyList<GuardComparison> Read(CilInstruction[] body, int start, LoopGuard guard) => [Answer];
    }
}
