// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RootSlotSetTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(130)]
    public void AllHoldsEverySlotOfTheFrameAndNoneHoldsNone(int count)
    {
        var all = RootSlotSet.All(count);
        var none = RootSlotSet.None(count);

        Assert.Equal(Enumerable.Range(0, count), all.ToArray());
        Assert.Equal(count, all.Count);
        Assert.Equal(count == 0, all.IsEmpty);
        Assert.Empty(none);
        Assert.True(none.IsEmpty);
        Assert.False(all.Contains(count));
        Assert.False(all.Contains(-1));
        Assert.True(all.SetEquals(RootSlotSet.Of(count, Enumerable.Range(0, count))));
    }

    [Fact]
    public void SetsCombineSlotBySlotAcrossWords()
    {
        var left = RootSlotSet.Of(130, [0, 5, 63, 64, 100, 129]);
        var right = RootSlotSet.Of(130, [5, 64, 101, 129]);

        Assert.Equal([5, 64, 129], left.Intersect(right).ToArray());
        Assert.Equal([0, 63, 100], left.Except(right).ToArray());
        Assert.Equal([0, 5, 63, 100, 129], left.Remove(64).ToArray());
        Assert.Same(left, left.Remove(65));
        Assert.Equal([0, 5, 63, 64, 100, 129], left.ToArray());
        Assert.False(left.SetEquals(right));
        Assert.True(left.SetEquals(RootSlotSet.Of(130, [129, 100, 64, 63, 5, 0, 5])));
    }

    // A result equal to one of the two sets is that set, without a copy; otherwise it is a new set.
    [Fact]
    public void AResultEqualToOneOfTheSetsIsThatSet()
    {
        var wide = RootSlotSet.Of(130, [0, 5, 64, 129]);
        var narrow = RootSlotSet.Of(130, [5, 129]);
        var apart = RootSlotSet.Of(130, [1, 65]);

        Assert.Same(narrow, narrow.Intersect(wide));
        Assert.Same(narrow, wide.Intersect(narrow));
        Assert.Same(wide, wide.Except(apart));
        var both = wide.Intersect(RootSlotSet.Of(130, [5, 65]));
        Assert.Equal([5], both.ToArray());
        Assert.NotSame(wide, both);
        Assert.Equal([0, 64], wide.Except(narrow).ToArray());
    }

    // Every slot but the ones taken out, across words; the set is made once, and slots outside the frame are errors.
    [Fact]
    public void AllButHoldsEverySlotButTheOnesTakenOut()
    {
        var building = RootSlotSet.AllBut(130);
        building.Remove(0);
        building.Remove(64);
        building.Remove(129);
        building.Remove(64);
        var made = building.ToSet();

        Assert.Equal(Enumerable.Range(0, 130).Except([0, 64, 129]), made.ToArray());
        Assert.Equal(127, made.Count);
        Assert.Throws<InvalidOperationException>(() => building.Remove(1));
        Assert.Throws<InvalidOperationException>(() => building.ToSet());
        Assert.Equal(127, made.Count);
        var small = RootSlotSet.AllBut(2);
        Assert.Throws<ArgumentOutOfRangeException>(() => small.Remove(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => small.Remove(-1));
        Assert.Equal([0, 1], small.ToSet().ToArray());
    }

    [Fact]
    public void TheReadOnlySetQueriesCompareWithAnySequence()
    {
        var set = RootSlotSet.Of(10, [1, 3]);

        Assert.True(set.IsSubsetOf([1, 3]));
        Assert.True(set.IsProperSubsetOf([1, 2, 3]));
        Assert.False(set.IsProperSubsetOf([1, 3]));
        Assert.True(set.IsSupersetOf([3]));
        Assert.True(set.IsProperSupersetOf([1]));
        Assert.False(set.IsProperSupersetOf([1, 3]));
        Assert.True(set.Overlaps([3, 4]));
        Assert.False(set.Overlaps([4]));
        Assert.True(set.SetEquals([3, 1, 1]));
        Assert.False(set.SetEquals([1]));
        var untyped = new List<object>();
        foreach (var slot in (IEnumerable)set) untyped.Add(slot);
        Assert.Equal([1, 3], untyped);
    }

    [Fact]
    public void SlotsOutsideTheFrameAndSetsOfOtherFramesAreErrors()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RootSlotSet.None(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RootSlotSet.Of(2, [2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => RootSlotSet.Of(2, [-1]));
        Assert.Throws<ArgumentNullException>(() => RootSlotSet.Of(2, null!));
        Assert.Throws<ArgumentException>(() => RootSlotSet.All(2).Intersect(RootSlotSet.All(65)));
        Assert.Throws<ArgumentNullException>(() => RootSlotSet.All(2).Except(null!));
        Assert.Throws<ArgumentNullException>(() => RootSlotSet.All(2).SetEquals((RootSlotSet)null!));
        Assert.Throws<ArgumentNullException>(() => RootSlotSet.All(2).Overlaps(null!));
    }
}
