// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

using static RangeFixture;

public sealed class RangeSlotsTests
{
    // Some slots with no range, in every shape the store takes: held at once, in parts, and in parts of parts, the last one incomplete.
    private static IntegerRange?[] Ranges(int count) =>
        [.. Enumerable.Range(0, count).Select(static slot => slot % 5 == 3 ? (IntegerRange?)null : R(slot, slot + 1))];

    private static RangeSlots Slots(IntegerRange?[] ranges) => RangeSlots.Create(ranges);

    public static TheoryData<int> Counts() => [0, 1, 8, 9, 64, 65, 130, 513];

    [Theory]
    [MemberData(nameof(Counts))]
    public void EverySlotHoldsWhatItWasGiven(int count)
    {
        var ranges = Ranges(count);
        var slots = Slots(ranges);

        Assert.Equal(count, slots.Count);
        Assert.Equal(ranges, slots);
        Assert.Equal(ranges, Enumerable.Range(0, count).Select(slot => slots[slot]));
        Assert.Equal(count, ((IEnumerable)slots).Cast<object?>().Count());
    }

    // The states that share the old slots don't see the change.
    [Theory]
    [MemberData(nameof(Counts))]
    public void AChangeIsSeenOnlyInTheSlotsItGives(int count)
    {
        var ranges = Ranges(count);
        var slots = Slots(ranges);
        for (var slot = 0; slot < count; slot++)
        {
            var changed = slots.With(slot, R(-9, 9));

            Assert.Equal([.. ranges[..slot], R(-9, 9), .. ranges[(slot + 1)..]], changed);
            Assert.Equal(ranges, slots);
            Assert.Same(slots, slots.With(slot, ranges[slot]));
        }
    }

    // As two arrays join slot by slot, and only the slots that differ are asked about.
    [Theory]
    [InlineData(5, new[] { 0, 4 })]
    [InlineData(64, new[] { 7, 8, 63 })]
    [InlineData(130, new[] { 0, 64, 129 })]
    [InlineData(513, new[] { 3, 100, 101, 512 })]
    public void TheSlotsThatDifferAreJoined(int count, int[] differing)
    {
        var here = Slots(Ranges(count));
        var there = differing.Aggregate(here, static (slots, slot) => slots.With(slot, R(-slot - 1, 1000)));
        var asked = new List<int>();

        var joined = here.Join(there, (slot, old, incoming) =>
        {
            asked.Add(slot);
            Assert.Equal((here[slot], there[slot]), (old, incoming));
            return incoming;
        });

        Assert.Equal(differing, asked);
        Assert.Equal((IEnumerable<IntegerRange?>)there, joined);
        Assert.True(joined.SameAs(there));
        Assert.False(joined.SameAs(here));
    }

    // The same content in parts of its own, as two paths that store the same leave it.
    [Theory]
    [MemberData(nameof(Counts))]
    public void WhatStaysTheSameIsNotReplaced(int count)
    {
        var slots = Slots(Ranges(count));
        var other = Slots(Ranges(count));

        Assert.Same(slots, slots.Join(slots, static (_, _, _) => throw new InvalidOperationException()));
        Assert.Same(slots, slots.Join(other, static (_, _, _) => throw new InvalidOperationException()));
        Assert.True(slots.SameAs(other));
        if (count > 0) Assert.Same(slots, slots.Join(other.With(count - 1, R(-5, 5)), static (_, old, _) => old));
    }

    [Theory]
    [MemberData(nameof(Counts))]
    public void TheEndsAreEveryRangesBoundsOnce(int count)
    {
        var slots = Slots(Ranges(count));
        var bounds = Ranges(count).OfType<IntegerRange>().SelectMany(static range => new[] { range.Low, range.High }).ToHashSet();

        Assert.Equal(bounds.Order(), slots.Ends.Order());
        Assert.Same(slots.Ends, slots.Ends);
        if (count == 0) return;
        Assert.Equal(bounds.Append(-7).Append(5000).Count(), slots.With(3 % count, R(-7, 5000)).Ends.Count + Lost(count));
    }

    // The bounds only slot 3 (or 0, where there is no slot 3) had.
    private static int Lost(int count) => count == 1 ? 2 : 0;

    [Fact]
    public void SlotsOfAnotherCountAreNotTheSame() => Assert.False(Slots(Ranges(8)).SameAs(Slots(Ranges(9))));

    [Theory]
    [MemberData(nameof(Counts))]
    public void ASlotOutsideIsRefused(int count)
    {
        var slots = Slots(Ranges(count));

        Assert.Throws<IndexOutOfRangeException>(() => slots[-1]);
        Assert.Throws<IndexOutOfRangeException>(() => slots[count]);
        Assert.Throws<IndexOutOfRangeException>(() => slots.With(-1, null));
        Assert.Throws<IndexOutOfRangeException>(() => slots.With(count, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => slots.Join(Slots(Ranges(count + 1)), static (_, old, _) => old));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var slots = Slots(Ranges(3));

        Assert.Throws<ArgumentNullException>(() => slots.Join(null!, static (_, old, _) => old));
        Assert.Throws<ArgumentNullException>(() => slots.Join(slots, null!));
        Assert.Throws<ArgumentNullException>(() => slots.SameAs(null!));
        Assert.Throws<ArgumentNullException>(() => new RangeSlotsBuilder(null!));
    }
}
