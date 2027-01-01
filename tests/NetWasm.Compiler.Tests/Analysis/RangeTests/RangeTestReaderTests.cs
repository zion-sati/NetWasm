// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.RangeTests;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RangeTests.RangeTestBodies;

namespace NetWasm.Compiler.Tests.Analysis.RangeTests;

public sealed class RangeTestReaderTests
{
    private static readonly (CilOperation, CilOperand)[] BelowFive = [X, Int(5), Do(CilOperation.CompareLessThanSigned)];
    private static readonly (CilOperation, CilOperand)[] AboveNine = [X, Int(9), Do(CilOperation.CompareGreaterThanSigned)];
    private static readonly (CilOperation, CilOperand)[] AtLeastFive = [.. BelowFive, Int(0), Do(CilOperation.CompareEqual)];
    private static readonly (CilOperation, CilOperand)[] AtMostNine = [.. AboveNine, Int(0), Do(CilOperation.CompareEqual)];

    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        Assert.Throws<ArgumentNullException>(() => new RangeTestReader(null!));
        Assert.Throws<ArgumentNullException>(() => new RangeTestReader(Comparisons()).Read(null!, 0));
    }

    [Fact]
    public void BothBoundsAreInsideAndEitherIsOutside()
    {
        AssertRange(inside: true, [.. AtLeastFive, .. AtMostNine, Do(CilOperation.BitwiseAnd)]);
        AssertRange(inside: true, [.. AtMostNine, .. AtLeastFive, Do(CilOperation.BitwiseAnd)]);
        AssertRange(inside: false, [.. BelowFive, .. AboveNine, Do(CilOperation.BitwiseOr)]);
    }

    // whenTrue, whenFalse, condition.
    [Fact]
    public void ASelectBetweenAComparisonAndAConstantJoinsItWithTheCondition()
    {
        AssertRange(inside: true, [.. AtMostNine, Int(0), .. AtLeastFive, Do(CilOperation.Select)]);
        AssertRange(inside: true, [Int(0), .. AtMostNine, .. BelowFive, Do(CilOperation.Select)]);
        AssertRange(inside: false, [.. AboveNine, Int(1), .. AtLeastFive, Do(CilOperation.Select)]);
        AssertRange(inside: false, [Int(1), .. AboveNine, .. BelowFive, Do(CilOperation.Select)]);
    }

    // The second branch is instruction 6 of the body, so 7 is just past it.
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanSigned, 9, CilOperation.BranchIfGreaterThanSigned, false)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 7, CilOperation.BranchIfLessThanOrEqualSigned, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 0, CilOperation.BranchIfLessThanOrEqualSigned, null)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 9, CilOperation.BranchIfLessThanOrEqualSigned, null)]
    [InlineData(CilOperation.BranchIfEqual, 9, CilOperation.BranchIfGreaterThanSigned, null)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 9, CilOperation.BranchIfEqual, null)]
    public void TwoBranchesJoinWhereTheFirstGoesToTheSecondsTargetOrPastIt(CilOperation first, int target, CilOperation second, bool? inside)
    {
        var body = Of(CliValueKind.I4, Return, X, Int(5), (first, new CilOperand.BranchTarget(target)),
            X, Int(9), (second, new CilOperand.BranchTarget(9)), Return, Return, Return);

        Assert.Equal(inside is { } joined ? new RangeTest(1, 6, body.Instructions[1], CliValueKind.I4, new(5, 9), joined) : null,
            new RangeTestReader(Comparisons()).Read(body, 6));
    }

    [Fact]
    public void ABranchAfterAnotherValueOrNothingIsNoRange()
    {
        var above = (CilOperation.BranchIfGreaterThanSigned, (CilOperand)new CilOperand.BranchTarget(0));

        Assert.Null(new RangeTestReader(Comparisons()).Read(Of(CliValueKind.I4, X, Int(9), above), 2));
        Assert.Null(new RangeTestReader(Comparisons()).Read(Of(CliValueKind.I4, [.. BelowFive, X, Int(9), above]), 5));
        Assert.Null(new RangeTestReader(Comparisons()).Read(Of(CliValueKind.I4, X, Int(9), Do(CilOperation.CompareLessThanSigned), Do(CilOperation.BitwiseAnd)), 3));
    }

    public static TheoryData<string> Unjoined =>
    [
        "one side", "one value", "no value", "all but one end", "two slots", "a slot and a local", "two signs", "another operation", "one comparison",
        "nothing first", "select of numbers", "select of two comparisons", "select of nothing",
    ];

    [Theory]
    [MemberData(nameof(Unjoined))]
    public void OtherPairsAreNoRange(string name)
    {
        var and = Do(CilOperation.BitwiseAnd);
        var select = Do(CilOperation.Select);
        (CilOperation, CilOperand)[] code = name switch
        {
            "one side" => [.. AtLeastFive, .. AboveNine, and],
            "one value" => [.. AtLeastFive, X, Int(6), Do(CilOperation.CompareLessThanSigned), and],
            "no value" => [.. BelowFive, .. AboveNine, and],
            "all but one end" => [.. BelowFive, .. AtMostNine, and],
            "two slots" => [.. AtLeastFive, Y, Int(9), Do(CilOperation.CompareLessThanSigned), and],
            "a slot and a local" => [.. AtLeastFive, Local, Int(9), Do(CilOperation.CompareLessThanSigned), and],
            "two signs" => [.. AtLeastFive, X, Int(9), Do(CilOperation.CompareLessThanUnsigned), and],
            "another operation" => [.. AtLeastFive, .. AtMostNine, Do(CilOperation.BitwiseXor)],
            "one comparison" => [.. AtLeastFive, Y, and],
            "nothing first" => [Y, .. AtLeastFive, and],
            "select of numbers" => [X, Y, .. BelowFive, select],
            "select of two comparisons" => [.. AtMostNine, .. AtMostNine, .. BelowFive, select],
            _ => [X, Int(0), .. BelowFive, select],
        };

        Assert.Null(new RangeTestReader(Comparisons()).Read(Of(CliValueKind.I4, code), code.Length - 1));
    }

    // The five instructions of a condition at the start of a body have nothing before them to select.
    [Fact]
    public void ASelectAtTheStartIsNotReadPastIt() =>
        Assert.Null(new RangeTestReader(Comparisons()).Read(Of(CliValueKind.I4, [.. AtMostNine, .. BelowFive, Do(CilOperation.Select)]), 8));

    private static void AssertRange(bool inside, (CilOperation, CilOperand)[] code)
    {
        // Something else is on the stack below.
        var body = Of(CliValueKind.I4, [Y, .. code]);

        Assert.Equal(new RangeTest(1, code.Length, body.Instructions.First(static load => load.Operand == X.Item2), CliValueKind.I4, new(5, 9), inside),
            new RangeTestReader(Comparisons()).Read(body, code.Length));
    }
}
