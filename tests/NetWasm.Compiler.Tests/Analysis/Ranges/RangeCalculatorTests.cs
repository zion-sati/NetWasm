// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class RangeCalculatorTests
{
    private static readonly string Full32 = "[-2147483648,2147483647]";

    // A conversion of an argument of a type, with the values it has.
    private static string Convert(CliTypeIdentity source, CilOperation operation, CilOperand.NumericConversion? conversion,
        long low, long high, CliValueKind kind = CliValueKind.I4)
    {
        var graph = Validated(Body([source], [],
            Code(CilOperation.LoadArgument, 0), Code(operation, conversion), Code(CilOperation.Pop), Code(CilOperation.Return)));
        var stack = Stack(Value(low, high));
        var computed = new RangeCalculator(new BranchDecider(new BranchNarrower())).Calculate(graph.Graph.MethodBody.Instructions[1], stack, kind, graph);
        Assert.Equal(computed is null ? 1 : 0, stack.Count);
        return Show(computed);
    }

    private static CilOperand.NumericConversion To(int bits, bool unsigned = false, bool isChecked = false,
        bool sourceUnsigned = false, bool native = false) => new(bits, unsigned, isChecked, sourceUnsigned, native);

    [Fact]
    public void AConversionKeepsValuesItsTargetHoldsAndWrapsOrThrowsForTheRest()
    {
        Assert.Equal("[1,9]", Convert(IntType, CilOperation.ConvertNumeric, To(8, unsigned: true), 1, 9));
        Assert.Equal("[0,255]", Convert(IntType, CilOperation.ConvertNumeric, To(8, unsigned: true), -1, 9));
        Assert.Equal("[0,9]", Convert(IntType, CilOperation.ConvertNumeric, To(8, unsigned: true, isChecked: true), -1, 9));
        Assert.Equal("[0,255]", Convert(IntType, CilOperation.ConvertNumeric, To(8, unsigned: true, isChecked: true), -9, -1));
        Assert.Equal("[3,4]", Convert(IntType, CilOperation.ConvertNumeric, To(8, sourceUnsigned: true), 3, 4));
        Assert.Equal(Full32, Convert(IntType, CilOperation.ConvertNumeric, To(8, sourceUnsigned: true), -1, 4));
        // A u4 target holds more than the pushed int32 does.
        Assert.Equal(Full32, Convert(LongType, CilOperation.ConvertNumeric, To(32, unsigned: true), -1, 5));
        Assert.Equal("[2,5]", Convert(LongType, CilOperation.ConvertInt32, null, 2, 5));
        Assert.Equal(Full32, Convert(LongType, CilOperation.ConvertInt32, null, 0, 1L << 40));
        Assert.Equal("[2,5]", Convert(IntType, CilOperation.ConvertInt64, null, 2, 5, CliValueKind.I8));
    }

    [Fact]
    public void FollowsNoConversionFromAFloatOrToANativeInteger()
    {
        Assert.Equal("?", Convert(DoubleType, CilOperation.ConvertNumeric, To(32), 0, 1));
        Assert.Equal("?", Convert(IntType, CilOperation.ConvertNumeric, To(0, native: true), 0, 1));
    }

    private static string Compute(CilOperation operation, IntegerRange? left, IntegerRange? right, CliValueKind kind = CliValueKind.I4)
    {
        var stack = Stack(new RangeValue(left, -1), new RangeValue(right, -1));
        var computed = new RangeCalculator(new BranchDecider(new BranchNarrower())).Calculate(At(0, operation), stack, kind, null!);
        Assert.Equal(computed is null ? 2 : 0, stack.Count);
        return Show(computed);
    }

    [Theory]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanSigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void AComparisonPushesZeroOrOne(CilOperation operation) => Assert.Equal("[0,1]", Compute(operation, R(0, 9), R(0, 9)));

    // Take's limit less one is never the -1 that stands for no limit.
    [Theory]
    [InlineData(CilOperation.CompareEqual, 0, 9, -1, -1, "[0,0]")]
    [InlineData(CilOperation.CompareEqual, 4, 4, 4, 4, "[1,1]")]
    [InlineData(CilOperation.CompareGreaterThanSigned, 5, 9, 2, 4, "[1,1]")]
    [InlineData(CilOperation.CompareGreaterThanSigned, 2, 5, 5, 9, "[0,0]")]
    [InlineData(CilOperation.CompareLessThanSigned, 2, 4, 5, 9, "[1,1]")]
    [InlineData(CilOperation.CompareLessThanSigned, 5, 9, 2, 5, "[0,0]")]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, 5, 9, -2, -1, "[0,1]")]
    [InlineData(CilOperation.CompareLessThanUnsigned, -2, -1, 5, 9, "[0,1]")]
    public void AComparisonTheRangesSettleGivesItsAnswer(CilOperation operation, long low, long high, long otherLow, long otherHigh,
        string expected) => Assert.Equal(expected, Compute(operation, R(low, high), R(otherLow, otherHigh)));

    [Fact]
    public void AComparisonOfNoIntegersPushesZeroOrOne() => Assert.Equal("[0,1]", Compute(CilOperation.CompareEqual, null, R(1, 1)));

    [Theory]
    [InlineData(CilOperation.Divide, 10, 20, 2, 5, "[2,10]")]
    [InlineData(CilOperation.DivideUnsigned, 10, 20, 2, 5, "[2,10]")]
    [InlineData(CilOperation.DivideUnsigned, -10, 20, 2, 5, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.DivideUnsigned, 10, 20, -2, 5, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.Remainder, 0, 100, 1, 10, "[0,9]")]
    [InlineData(CilOperation.RemainderUnsigned, 0, 100, 1, 10, "[0,9]")]
    [InlineData(CilOperation.BitwiseAnd, 0, 100, 0, 10, "[0,10]")]
    [InlineData(CilOperation.BitwiseAnd, 0, 100, -1, 10, "[0,100]")]
    [InlineData(CilOperation.BitwiseAnd, -1, 100, 0, 10, "[0,10]")]
    [InlineData(CilOperation.BitwiseAnd, -1, 100, -1, 10, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.ShiftRightSigned, -8, 40, 2, 2, "[-2,10]")]
    [InlineData(CilOperation.ShiftRightSigned, -8, 40, 1, 2, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.ShiftRightSigned, -8, 40, -1, -1, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.ShiftRightSigned, -8, 40, 32, 32, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.ShiftRightUnsigned, 8, 40, 2, 2, "[2,10]")]
    [InlineData(CilOperation.ShiftRightUnsigned, -8, 40, 28, 28, "[0,15]")]
    [InlineData(CilOperation.ShiftRightUnsigned, 8, 40, 0, 0, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.ShiftRightUnsigned, 8, 40, 1, 2, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.ShiftRightUnsigned, 8, 40, 32, 32, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.Add, 1, 2, 3, 4, "[4,6]")]
    [InlineData(CilOperation.Add, 1, 2147483647, 1, 1, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.Subtract, 1, 2, 3, 4, "[-3,-1]")]
    [InlineData(CilOperation.Multiply, 2, 3, 4, 5, "[8,15]")]
    [InlineData(CilOperation.AddChecked, 1, 2147483647, 1, 1, "[2,2147483647]")]
    [InlineData(CilOperation.SubtractChecked, -2147483648, 0, 1, 1, "[-2147483648,-1]")]
    [InlineData(CilOperation.MultiplyChecked, 100000, 100000, 100000, 100000, "[-2147483648,2147483647]")]
    [InlineData(CilOperation.AddCheckedUnsigned, 1, 2, 3, 4, "[4,6]")]
    [InlineData(CilOperation.SubtractCheckedUnsigned, 1, 9, 3, 4, "[0,6]")]
    [InlineData(CilOperation.MultiplyCheckedUnsigned, 2, 3, 4, 5, "[8,15]")]
    [InlineData(CilOperation.AddCheckedUnsigned, -1, 2, 3, 4, "[-2147483648,2147483647]")]
    public void ArithmeticThatCannotWrapGivesItsExactRange(CilOperation operation, long low, long high, long otherLow,
        long otherHigh, string expected) => Assert.Equal(expected, Compute(operation, R(low, high), R(otherLow, otherHigh)));

    [Fact]
    public void AnOperandThatMayBeAnyValueGivesAnyValue()
    {
        Assert.Equal(Full32, Compute(CilOperation.Add, null, R(0, 1)));
        Assert.Equal(Full32, Compute(CilOperation.Add, R(0, 1), null));
        Assert.Equal("[-9223372036854775808,9223372036854775807]", Compute(CilOperation.Add, null, null, CliValueKind.I8));
    }

    [Fact]
    public void ALongShiftsOverSixtyFourBits() =>
        Assert.Equal("[0,68719476735]", Compute(CilOperation.ShiftRightUnsigned, R(-8, 40), R(28, 28), CliValueKind.I8));

    [Fact]
    public void FollowsOnlyIntegerResultsOfTheOperationsItKnows()
    {
        Assert.Equal("?", Compute(CilOperation.Add, R(0, 1), R(0, 1), CliValueKind.F8));
        Assert.Equal("?", Compute(CilOperation.ShiftLeft, R(0, 1), R(0, 1)));
    }
}
