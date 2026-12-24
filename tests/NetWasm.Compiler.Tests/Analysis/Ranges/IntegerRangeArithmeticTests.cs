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

public sealed class IntegerRangeArithmeticTests
{
    [Theory]
    [InlineData(CilOperation.Add, "[-1,13]")]
    [InlineData(CilOperation.AddChecked, "[-1,13]")]
    [InlineData(CilOperation.AddCheckedUnsigned, "[-1,13]")]
    [InlineData(CilOperation.Subtract, "[-9,5]")]
    [InlineData(CilOperation.SubtractChecked, "[-9,5]")]
    [InlineData(CilOperation.SubtractCheckedUnsigned, "[-9,5]")]
    [InlineData(CilOperation.Multiply, "[-18,42]")]
    [InlineData(CilOperation.MultiplyChecked, "[-18,42]")]
    [InlineData(CilOperation.MultiplyCheckedUnsigned, "[-18,42]")]
    [InlineData(CilOperation.Divide, "?")]
    public void GivesTheExactRangeOfSumsDifferencesAndProducts(CilOperation operation, string expected) =>
        Assert.Equal(expected, Show(IntegerRangeArithmetic.Exact(operation, R(-3, 7), R(2, 6))));

    [Fact]
    public void KnowsWhatAConversionsTargetHolds()
    {
        Assert.Equal("[0,255]", Show(IntegerRangeArithmetic.Target(new(8, true, false, false, false))));
        Assert.Equal("[-32768,32767]", Show(IntegerRangeArithmetic.Target(new(16, false, false, false, false))));
    }

    [Theory]
    [InlineData(-20, 20, -2, 5, "[-20,20]")]
    [InlineData(10, 20, 2, 5, "[2,10]")]
    [InlineData(10, 20, -5, -2, "[-10,-2]")]
    [InlineData(10, 20, 0, 0, "?")]
    public void AQuotientIsBoundedOverEachSignOfDivisor(long low, long high, long byLow, long byHigh, string expected) =>
        Assert.Equal(expected, Show(IntegerRangeArithmetic.Quotient(R(low, high), R(byLow, byHigh))));

    [Theory]
    [InlineData(0, 100, 1, 10, "[0,9]")]
    [InlineData(-100, 3, -4, 4, "[-3,3]")]
    [InlineData(5, 7, 0, 0, "?")]
    public void ARemainderIsSmallerThanItsDivisorWithItsDividendsSign(long low, long high, long byLow, long byHigh, string expected) =>
        Assert.Equal(expected, Show(IntegerRangeArithmetic.Remainder(R(low, high), R(byLow, byHigh))));

    [Fact]
    public void PopTakesTheTopOfTheStack()
    {
        var stack = Stack(Value(1, 1), Value(2, 2));

        Assert.Equal(Value(2, 2), RangeStacks.Pop(stack));
        Assert.Single(stack);
    }
}
