// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RangeTests;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RangeTests.RangeTestBodies;

namespace NetWasm.Compiler.Tests.Analysis.RangeTests;

public sealed class SlotRangeReaderTests
{
    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        Assert.Throws<ArgumentNullException>(() => new SlotRangeReader(null!, new ArgumentKindReader()));
        Assert.Throws<ArgumentNullException>(() => new SlotRangeReader(new IntegerConstantReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Comparisons().Read(null!, 0));
    }

    [Theory]
    [InlineData(CilOperation.CompareLessThanSigned, 5, int.MinValue, 4L)]
    [InlineData(CilOperation.CompareGreaterThanSigned, 5, 6L, int.MaxValue)]
    [InlineData(CilOperation.CompareLessThanSigned, -5, int.MinValue, -6L)]
    [InlineData(CilOperation.CompareLessThanUnsigned, 5, 0L, 4L)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, 5, 6L, uint.MaxValue)]
    [InlineData(CilOperation.CompareLessThanUnsigned, -5, 0L, uint.MaxValue - 5L)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, -5, uint.MaxValue - 3L, uint.MaxValue)]
    public void AComparisonIsTrueUpToOrFromItsConstant(CilOperation operation, int constant, long low, long high)
    {
        var body = Of(CliValueKind.I4, X, Int(constant), Do(operation), Return);

        var read = Comparisons().Read(body, 2)!;

        Assert.Equal(new IntegerRange(low, high), read.Values);
        Assert.Equal((0, body.Instructions[0], CliValueKind.I4), (read.First, read.Load, read.Kind));
    }

    // The values the branch is taken for, with the constant on the right and on the left.
    [Theory]
    [InlineData(CilOperation.BranchIfLessThanSigned, int.MinValue, 4L, 6L, int.MaxValue)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, int.MinValue, 5L, 5L, int.MaxValue)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 6L, int.MaxValue, int.MinValue, 4L)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 5L, int.MaxValue, int.MinValue, 5L)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 0L, 4L, 6L, uint.MaxValue)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 0L, 5L, 5L, uint.MaxValue)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 6L, uint.MaxValue, 0L, 4L)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 5L, uint.MaxValue, 0L, 5L)]
    public void ABranchIsTakenUpToOrFromTheConstantOnEitherSide(CilOperation operation, long low, long high, long mirroredLow, long mirroredHigh)
    {
        var branch = (operation, (CilOperand)new CilOperand.BranchTarget(0));

        var right = Comparisons().Read(Of(CliValueKind.I4, Return, X, Int(5), branch), 3)!;
        var left = Comparisons().Read(Of(CliValueKind.I4, Return, Int(5), Local, branch), 3)!;

        Assert.Equal((new IntegerRange(low, high), 1, CilOperation.LoadArgument), (right.Values, right.First, right.Load.Operation));
        Assert.Equal((new IntegerRange(mirroredLow, mirroredHigh), 1, CilOperation.LoadLocal), (left.Values, left.First, left.Load.Operation));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, int.MinValue, 4L)]
    [InlineData(CilOperation.BranchIfFalse, 5L, int.MaxValue)]
    public void ABranchOnAComparisonsResultIsTakenForItsValues(CilOperation operation, long low, long high)
    {
        var read = Comparisons().Read(Of(CliValueKind.I4, X, Int(5), Do(CilOperation.CompareLessThanSigned),
            (operation, new CilOperand.BranchTarget(0))), 3)!;

        Assert.Equal((new IntegerRange(low, high), 0), (read.Values, read.First));
    }

    [Theory]
    [InlineData(1, 5L, int.MaxValue)]
    [InlineData(2, int.MinValue, 4L)]
    public void ComparingTheResultWithZeroTurnsItAround(int times, long low, long high)
    {
        var code = new List<(CilOperation, CilOperand)> { X, Int(5), Do(CilOperation.CompareLessThanSigned) };
        for (var time = 0; time < times; time++) code.AddRange([Int(0), Do(CilOperation.CompareEqual)]);

        var read = Comparisons().Read(Of(CliValueKind.I4, [.. code]), code.Count - 1)!;

        Assert.Equal((new IntegerRange(low, high), 0), (read.Values, read.First));
    }

    // A merged condition is made 0 or 1 by `0 cgt.un`, which on a slot is a comparison like any other.
    [Fact]
    public void TestingTheResultForNotBeingZeroKeepsIt()
    {
        var notZero = Do(CilOperation.CompareGreaterThanUnsigned);

        var kept = Comparisons().Read(Of(CliValueKind.I4, X, Int(5), Do(CilOperation.CompareLessThanSigned), Int(0), Do(CilOperation.CompareEqual), Int(0), notZero), 6)!;

        Assert.Equal((new IntegerRange(5, int.MaxValue), 0), (kept.Values, kept.First));
        Assert.Equal(new IntegerRange(1, uint.MaxValue), Comparisons().Read(Of(CliValueKind.I4, X, Int(0), notZero), 2)!.Values);
        Assert.Equal(new IntegerRange(1, uint.MaxValue), Comparisons().Read(Of(CliValueKind.I4, Local, Int(0), notZero), 2)!.Values);
    }

    // x > 5 turned around reaches down to the lowest value.
    [Fact]
    public void ALowerBoundTurnedAroundIsAnUpperOne()
    {
        var read = Comparisons().Read(Of(CliValueKind.I4, X, Int(5), Do(CilOperation.CompareGreaterThanSigned), Int(0), Do(CilOperation.CompareEqual)), 4)!;

        Assert.Equal(new IntegerRange(int.MinValue, 5), read.Values);
    }

    [Fact]
    public void ALongsConstantMayBeAWidenedInt()
    {
        var read = Comparisons().Read(Of(CliValueKind.I8, X, Int(-5), Do(CilOperation.ConvertInt64), Do(CilOperation.CompareGreaterThanUnsigned)), 3)!;

        Assert.Equal((new IntegerRange(ulong.MaxValue - 3, ulong.MaxValue), CliValueKind.I8), (read.Values, read.Kind));
    }

    public static TheoryData<string> Others => ["no value", "every value", "equality", "two slots", "computed", "wider slot", "address", "short", "constant at the start", "zero test of a slot", "equality with the constant first", "branch on a slot"];

    [Theory]
    [MemberData(nameof(Others))]
    public void EverythingElseIsNoSuchComparison(string name)
    {
        var below = Do(CilOperation.CompareLessThanSigned);
        (CilOperation, CilOperand)[] code = name switch
        {
            "no value" => [X, Int(int.MinValue), below],
            "every value" => [X, Int(int.MinValue), below, Int(0), Do(CilOperation.CompareEqual)],
            "equality" => [X, Int(5), Do(CilOperation.CompareEqual)],
            "two slots" => [X, Y, below],
            "computed" => [X, Y, Do(CilOperation.Add), Int(5), below],
            "wider slot" => [X, Long(5), below],
            "address" => [(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), Int(5), below],
            "short" => [Int(5), below],
            "constant at the start" => [Int(5), Do(CilOperation.ConvertInt64), below],
            "zero test of a slot" => [X, Int(0), Do(CilOperation.CompareEqual)],
            "equality with the constant first" => [Y, Int(5), X, (CilOperation.BranchIfEqual, new CilOperand.BranchTarget(0))],
            _ => [X, (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0))],
        };

        Assert.Null(Comparisons().Read(Of(CliValueKind.I4, code), code.Length - 1));
    }

    // A native integer's size is the target's.
    [Fact]
    public void ANativeIntegerIsNotRead() =>
        Assert.Null(Comparisons().Read(Of(CliValueKind.NativeInt, X, Int(5), Do(CilOperation.ConvertNativeInt), Do(CilOperation.CompareLessThanSigned)), 3));
}
