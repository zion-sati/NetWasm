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

public sealed class ComparisonTestReaderTests
{
    private static ComparisonTest? Read(CilOperation operation, params RangeValue[] stack) =>
        new ComparisonTestReader().Read(operation, Stack(stack));

    private static readonly RangeValue Left = Value(0, 9, slot: 0);
    private static readonly RangeValue Right = Value(5, 5, slot: 1);
    private static readonly RangeValue Zero = Value(0, 0);
    private static readonly ComparisonTest Less = new(RangeComparison.Less, Left, Right);

    [Theory]
    [InlineData(CilOperation.CompareEqual, RangeComparison.Equal)]
    [InlineData(CilOperation.CompareLessThanSigned, RangeComparison.Less)]
    [InlineData(CilOperation.CompareGreaterThanSigned, RangeComparison.Greater)]
    public void SaysWhatAComparisonsResultMeansOfItsOperands(CilOperation operation, object relation) =>
        Assert.Equal(new((RangeComparison)relation, Left, Right), Read(operation, Left with { Test = Less }, Right));

    [Fact]
    public void AComparisonsResultTestedAgainstZeroIsItsOpposite()
    {
        var compared = Value(0, 1, test: Less);

        Assert.Equal(new(RangeComparison.GreaterOrEqual, Left, Right), Read(CilOperation.CompareEqual, compared, Zero));
        Assert.Equal(new(RangeComparison.Equal, compared with { Test = null }, Right), Read(CilOperation.CompareEqual, compared, Right));
    }

    [Fact]
    public void NothingElseIsATest()
    {
        Assert.Null(Read(CilOperation.CompareLessThanUnsigned, Left, Right));
        Assert.Null(Read(CilOperation.CompareEqual, Left));
    }
}
