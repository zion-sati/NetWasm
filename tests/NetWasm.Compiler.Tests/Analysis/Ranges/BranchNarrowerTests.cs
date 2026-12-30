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

public sealed class BranchNarrowerTests
{
    // Narrows the two slots that hold the compared values, and says what they can hold after.
    private static string Narrow(IntegerRange a, IntegerRange b, object relation)
    {
        var slots = new RangeSlotsBuilder([a, b]);
        return new BranchNarrower().Narrow(slots, [new(a, 0), new(b, 1)], (RangeComparison)relation) ? Show(slots.Slots) : "no";
    }

    [Theory]
    [InlineData(0, 9, 5, 12, RangeComparison.Equal, "[5,9] [5,9]")]
    [InlineData(0, 4, 5, 12, RangeComparison.Equal, "no")]
    [InlineData(0, 9, 0, 0, RangeComparison.NotEqual, "[1,9] [0,0]")]
    [InlineData(0, 9, 9, 9, RangeComparison.NotEqual, "[0,8] [9,9]")]
    [InlineData(0, 9, 5, 5, RangeComparison.NotEqual, "[0,9] [5,5]")]
    [InlineData(3, 3, 3, 8, RangeComparison.NotEqual, "[3,3] [4,8]")]
    [InlineData(3, 3, 3, 3, RangeComparison.NotEqual, "no")]
    [InlineData(0, 9, 0, 5, RangeComparison.Less, "[0,4] [1,5]")]
    [InlineData(5, 9, 0, 5, RangeComparison.Less, "no")]
    [InlineData(0, 9, 0, 5, RangeComparison.LessOrEqual, "[0,5] [0,5]")]
    [InlineData(6, 9, 0, 5, RangeComparison.LessOrEqual, "no")]
    [InlineData(0, 9, 4, 12, RangeComparison.Greater, "[5,9] [4,8]")]
    [InlineData(0, 4, 4, 12, RangeComparison.Greater, "no")]
    [InlineData(0, 9, 4, 12, RangeComparison.GreaterOrEqual, "[4,9] [4,9]")]
    [InlineData(0, 3, 4, 12, RangeComparison.GreaterOrEqual, "no")]
    [InlineData(-9, 3, 4, 12, RangeComparison.LessUnsigned, "[-9,3] [4,12]")]
    [InlineData(-9, 3, 4, 12, RangeComparison.LessOrEqualUnsigned, "[-9,3] [4,12]")]
    [InlineData(-9, 3, 4, 12, RangeComparison.GreaterUnsigned, "[-9,3] [4,12]")]
    [InlineData(-9, 3, 4, 12, RangeComparison.GreaterOrEqualUnsigned, "[-9,3] [4,12]")]
    public void NarrowsTheSlotsTheComparedValuesCameFrom(long low, long high, long otherLow, long otherHigh, object relation,
        string expected) => Assert.Equal(expected, Narrow(R(low, high), R(otherLow, otherHigh), relation));

    [Fact]
    public void AValueAloneIsComparedWithZero()
    {
        var slots = new RangeSlotsBuilder([R(0, 1)]);

        Assert.True(new BranchNarrower().Narrow(slots, [Value(0, 1, slot: 0)], RangeComparison.NotEqual));
        Assert.Equal("[1,1]", Show(slots.Slots));
    }

    [Fact]
    public void LeavesWhatItCannotFollow()
    {
        var narrower = new BranchNarrower();
        var slots = new RangeSlotsBuilder([null, R(0, 9)]);

        // No range for a value: nothing is known. No slot, or an unfollowed one: nothing to narrow.
        Assert.True(narrower.Narrow(slots, [new(null, 1), Value(3, 3)], RangeComparison.Equal));
        Assert.True(narrower.Narrow(slots, [Value(0, 9, slot: 0), Value(3, 3)], RangeComparison.Equal));
        Assert.Equal("? [0,9]", Show(slots.Slots));
    }

    // Slot 1 holds slot 0's value less 3.
    [Fact]
    public void ASlotThatHoldsASumNarrowsTheSlotItIsASumOf()
    {
        var slots = Less3();

        Assert.True(new BranchNarrower().Narrow(slots, [Value(-3, 97, slot: 1), Value(40, 40)], RangeComparison.Less));
        Assert.Equal("[0,42] [-3,39]", Show(slots.Slots));
        Assert.False(new BranchNarrower().Narrow(Less3(), [Value(-3, 97, slot: 1), Value(98, 98)], RangeComparison.Greater));
        // The slot's own range rules the edge out, though the sum's does not.
        Assert.False(new BranchNarrower().Narrow(Less3(R(0, 10)), [Value(-3, 97, slot: 1), Value(40, 40)], RangeComparison.Greater));

        static RangeSlotsBuilder Less3(IntegerRange? source = null) =>
            new([source ?? R(0, 100), R(-3, 97)]) { Sums = SlotSums.None.Stored(1, new(0, -3)) };
    }

    [Fact]
    public void AComparedSumNarrowsItsSlot()
    {
        var slots = new RangeSlotsBuilder([R(0, 100)]);

        Assert.True(new BranchNarrower().Narrow(slots, [Value(5, 105) with { Sum = new(0, 5) }, Value(25, 25)], RangeComparison.LessOrEqual));
        Assert.Equal("[0,20]", Show(slots.Slots));
        // Nothing is known of a slot that is not followed.
        Assert.True(new BranchNarrower().Narrow(new RangeSlotsBuilder([null]), [Value(5, 105) with { Sum = new(0, 5) }], RangeComparison.Equal) is false);
        Assert.True(new BranchNarrower().Narrow(new RangeSlotsBuilder([null]), [Value(0, 105) with { Sum = new(0, 5) }], RangeComparison.Equal));
    }

    [Fact]
    public void ASlotThatCannotHoldTheNarrowedValueRulesTheEdgeOut()
    {
        var slots = new RangeSlotsBuilder([R(20, 30), R(20, 30)]);
        var narrower = new BranchNarrower();

        Assert.False(narrower.Narrow(slots, [Value(0, 9, slot: 0), Value(3, 3)], RangeComparison.Equal));
        Assert.False(narrower.Narrow(slots, [Value(3, 3), Value(0, 9, slot: 1)], RangeComparison.Equal));
    }
}
