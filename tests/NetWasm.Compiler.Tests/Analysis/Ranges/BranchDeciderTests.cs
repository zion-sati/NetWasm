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

public sealed class BranchDeciderTests
{
    private sealed class Edges(bool taken, bool notTaken) : IBranchNarrower
    {
        public List<(string Values, RangeComparison Relation)> Asked { get; } = [];

        public bool Narrow(RangeSlotsBuilder slots, RangeValue[] compared, RangeComparison relation)
        {
            Assert.Empty(slots.Slots);
            Asked.Add((Show(compared), relation));
            return Asked.Count == 1 ? taken : notTaken;
        }
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, null)]
    [InlineData(false, false, null)]
    public void DecidesABranchOnlyOneOfWhoseEdgesCanRun(bool taken, bool notTaken, bool? expected)
    {
        var edges = new Edges(taken, notTaken);

        Assert.Equal(expected, new BranchDecider(edges).Decide(CilOperation.BranchIfEqual, [R(7, 7), R(0, 1), R(2, 3)]));
        Assert.Equal([("[0,1]@-1 [2,3]@-1", RangeComparison.Equal), ("[0,1]@-1 [2,3]@-1", RangeComparison.NotEqual)], edges.Asked);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ATestOfOneValueTakesTheTop(CilOperation operation)
    {
        var edges = new Edges(true, false);

        new BranchDecider(edges).Decide(operation, [R(7, 7), R(0, 1)]);

        Assert.All(edges.Asked, asked => Assert.Equal("[0,1]@-1", asked.Values));
    }

    [Fact]
    public void SaysNothingOfWhatIsNotAComparison()
    {
        var edges = new Edges(true, false);

        Assert.Null(new BranchDecider(edges).Decide(CilOperation.Add, [R(0, 1), R(0, 1)]));
        Assert.Empty(edges.Asked);
    }

    [Fact]
    public void RejectsAMissingNarrower() => Assert.Throws<ArgumentNullException>(() => new BranchDecider(null!));
}
