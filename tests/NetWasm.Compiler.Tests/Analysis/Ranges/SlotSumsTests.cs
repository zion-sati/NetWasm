// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Ranges;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class SlotSumsTests
{
    [Fact]
    public void AStoreMakesItsSlotTheSumAndForgetsTheSumsOfTheSlot()
    {
        var sums = SlotSums.None.Stored(1, new(0, 5)).Stored(2, new(1, 7)).Stored(3, new(0, 9));

        Assert.Equal(new SlotSum(0, 5), sums[1]);
        Assert.Equal(new SlotSum(1, 7), sums[2]);
        Assert.Null(sums[0]);

        var stored = sums.Stored(1, null);

        Assert.Null(stored[1]);
        Assert.Null(stored[2]);
        Assert.Equal(new SlotSum(0, 9), stored[3]);
    }

    [Fact]
    public void ASlotIsNoSumOfItself() => Assert.Same(SlotSums.None, SlotSums.None.Stored(1, new(1, 1)));

    [Fact]
    public void AStoreThatForgetsNothingChangesNothing()
    {
        var sums = SlotSums.None.Stored(1, new(0, 5));

        Assert.Same(sums, sums.Stored(2, null));
        Assert.Same(SlotSums.None, sums.Stored(0, null));
        Assert.Same(SlotSums.None, SlotSums.None.Stored(0, null));
    }

    [Fact]
    public void TwoPathsKnowInCommonWhatBothKnow()
    {
        var one = SlotSums.None.Stored(1, new(0, 5)).Stored(2, new(0, 7));
        var other = SlotSums.None.Stored(1, new(0, 5)).Stored(2, new(0, 8));

        Assert.Equal(SlotSums.None.Stored(1, new(0, 5)), one.Common(other));
        Assert.Same(one, one.Common(one));
        Assert.Same(one, one.Common(SlotSums.None.Stored(1, new(0, 5)).Stored(2, new(0, 7))));
        Assert.Same(SlotSums.None, one.Common(SlotSums.None));
        Assert.Same(SlotSums.None, SlotSums.None.Common(one));
    }

    [Fact]
    public void AreTheSameWhenTheyKnowTheSame()
    {
        var one = SlotSums.None.Stored(1, new(0, 5));

        Assert.True(one.Equals(one));
        Assert.Equal(SlotSums.None.Stored(1, new(0, 5)), one);
        Assert.Equal(SlotSums.None.Stored(1, new(0, 5)).GetHashCode(), one.GetHashCode());
        Assert.NotEqual(SlotSums.None.Stored(1, new(0, 6)), one);
        Assert.NotEqual(SlotSums.None.Stored(2, new(0, 5)), one);
        Assert.NotEqual(SlotSums.None, one);
    }

    [Fact]
    public void AStateHoldsAnotherOnlyWithItsSums()
    {
        var state = new RangeState([R(0, 1)], []) { Sums = SlotSums.None.Stored(1, new(0, 5)) };

        Assert.True(state.Holds(state with { }));
        Assert.False(state.Holds(state with { Sums = SlotSums.None }));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => SlotSums.None.Common(null!));
        Assert.False(SlotSums.None.Equals(null));
    }
}
