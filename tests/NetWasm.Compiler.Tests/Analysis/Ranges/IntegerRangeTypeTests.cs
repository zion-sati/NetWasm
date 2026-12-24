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

public sealed class IntegerRangeTypeTests
{
    [Fact]
    public void KnowsWhatItHolds()
    {
        Assert.Equal(IntegerRange.Int32, IntegerRange.Of(CliValueKind.I4));
        Assert.Equal(IntegerRange.Int64, IntegerRange.Of(CliValueKind.I8));
        Assert.Null(IntegerRange.Of(CliValueKind.F8));
        Assert.True(R(1, 3).Contains(3));
        Assert.False(R(1, 3).Contains(4));
        Assert.False(R(1, 3).Contains(0));
        Assert.True(R(2, 3).Within(R(2, 3)));
        Assert.False(R(1, 3).Within(R(2, 3)));
        Assert.False(R(2, 4).Within(R(2, 3)));
        Assert.Equal(R(1, 9), R(5, 9).Union(R(1, 6)));
        Assert.Equal(R(5, 6), R(5, 9).Intersect(R(1, 6)));
        Assert.Null(R(7, 9).Intersect(R(1, 6)));
    }
}
