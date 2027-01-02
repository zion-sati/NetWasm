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

public sealed class RangeComparisonsTests
{
    [Theory]
    [InlineData(RangeComparison.Equal, RangeComparison.NotEqual)]
    [InlineData(RangeComparison.NotEqual, RangeComparison.Equal)]
    [InlineData(RangeComparison.Less, RangeComparison.GreaterOrEqual)]
    [InlineData(RangeComparison.GreaterOrEqual, RangeComparison.Less)]
    [InlineData(RangeComparison.LessOrEqual, RangeComparison.Greater)]
    [InlineData(RangeComparison.Greater, RangeComparison.LessOrEqual)]
    public void OppositesAreOpposites(object relation, object opposite) =>
        Assert.Equal((RangeComparison)opposite, RangeComparisons.Opposite((RangeComparison)relation));

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, RangeComparison.NotEqual, RangeComparison.Equal)]
    [InlineData(CilOperation.BranchIfFalse, RangeComparison.Equal, RangeComparison.NotEqual)]
    [InlineData(CilOperation.BranchIfEqual, RangeComparison.Equal, RangeComparison.NotEqual)]
    [InlineData(CilOperation.BranchIfNotEqual, RangeComparison.NotEqual, RangeComparison.Equal)]
    [InlineData(CilOperation.BranchIfLessThanSigned, RangeComparison.Less, RangeComparison.GreaterOrEqual)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, RangeComparison.LessOrEqual, RangeComparison.Greater)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, RangeComparison.Greater, RangeComparison.LessOrEqual)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, RangeComparison.GreaterOrEqual, RangeComparison.Less)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, RangeComparison.LessUnsigned, RangeComparison.GreaterOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, RangeComparison.LessOrEqualUnsigned, RangeComparison.GreaterUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, RangeComparison.GreaterUnsigned, RangeComparison.LessOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, RangeComparison.GreaterOrEqualUnsigned, RangeComparison.LessUnsigned)]
    public void ABranchsEdgesSatisfyItsComparisonAndTheOpposite(CilOperation operation, object taken, object notTaken)
    {
        Assert.Equal((RangeComparison)taken, RangeComparisons.Of(operation, true));
        Assert.Equal((RangeComparison)notTaken, RangeComparisons.Of(operation, false));
    }

    [Fact]
    public void AnUnconditionalBranchComparesNothing()
    {
        Assert.Null(RangeComparisons.Of(CilOperation.Branch, true));
        Assert.Null(RangeComparisons.Of(CilOperation.Add, false));
    }
}
