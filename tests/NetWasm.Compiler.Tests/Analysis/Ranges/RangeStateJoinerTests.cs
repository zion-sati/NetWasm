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

public sealed class RangeStateJoinerTests
{
    private static readonly IntegerRange?[] Bounds = [IntegerRange.Int32, null, R(0, 255)];

    private static RangeState State(RangeSlots slots, params RangeValue[] stack) => new(slots, ImmutableList.CreateRange(stack));

    private static RangeState Join(RangeState previous, RangeState next, RangeWidening widening, params CliValueKind[] kinds) =>
        new RangeStateJoiner().Join(previous, next, Bounds, [.. kinds], widening);

    [Fact]
    public void HoldsBothStatesValuesAndKeepsOnlyTheSlotsTheyShare()
    {
        var test = new ComparisonTest(RangeComparison.Less, Value(0, 1), Value(2, 3));
        var previous = State([R(0, 5), null, R(10, 20)], Value(0, 1, slot: 0, test), Value(3, 3, slot: 1));
        var next = State([R(2, 9), null, R(0, 30)], Value(2, 2, slot: 0, test), Value(1, 1, slot: 2));

        var joined = Join(previous, next, RangeWidening.None, CliValueKind.I4, CliValueKind.I4);

        Assert.Equal("[0,9] ? [0,30]", Show(joined.Slots));
        Assert.Equal("[0,2]@0 [1,3]@-1", Show(joined.Stack));
        Assert.All(joined.Stack, value => Assert.Null(value.Test));
    }

    [Fact]
    public void KeepsTheSumsBothStatesKnow()
    {
        var shared = SlotSums.None.Stored(1, new(0, 5));
        var previous = State([null, null, null]) with { Sums = shared.Stored(2, new(0, 7)) };
        var next = State([null, null, null]) with { Sums = shared.Stored(2, new(0, 8)) };

        Assert.Equal(shared, Join(previous, next, RangeWidening.None).Sums);
    }

    // A native integer has a range only as an array's length, so where another meets it there is none.
    [Fact]
    public void AValueWithARangeOnOnlyOneSideHasNone()
    {
        var (length, native) = (State([null, null, null], Value(0, 9)), State([null, null, null], new RangeValue(null, -1)));

        Assert.Equal("?@-1", Show(Join(length, native, RangeWidening.Limits, CliValueKind.NativeInt).Stack));
        Assert.Equal("?@-1", Show(Join(native, length, RangeWidening.Limits, CliValueKind.NativeInt).Stack));
        Assert.Equal("[0,9]@-1", Show(Join(length, length, RangeWidening.Limits, CliValueKind.NativeInt).Stack));
    }

    [Fact]
    public void WidensAGrowingBoundToTheNearestThresholdWithinItsLimits()
    {
        // Slot 0 grows both ways, to the nearest bounds beyond 7 and 30 among all the states' bounds.
        var joined = Join(State([R(10, 20), null, R(5, 100)]), State([R(7, 30), null, R(5, 9)]), RangeWidening.Thresholds);
        // With no bound beyond, to its limits.
        var limited = Join(State([R(10, 20), null, R(10, 20)]), State([R(7, 30), null, R(10, 20)]), RangeWidening.Thresholds);

        Assert.Equal("[5,100] ? [5,100]", Show(joined.Slots));
        Assert.Equal("[-2147483648,2147483647] ? [10,20]", Show(limited.Slots));
    }

    [Fact]
    public void WidensAGrowingBoundToItsLimitAndKeepsOneThatDidNotGrow()
    {
        var joined = Join(State([R(0, 5), null, R(3, 9)]), State([R(0, 6), null, R(2, 9)]), RangeWidening.Limits);

        Assert.Equal("[0,2147483647] ? [0,9]", Show(joined.Slots));
    }

    [Fact]
    public void AStackValueWithoutLimitsOnlyUnites()
    {
        var joined = Join(State([R(0, 0), null, R(0, 0)], Value(1, 2), new RangeValue(null, -1)),
            State([R(0, 0), null, R(0, 0)], Value(1, 4), new RangeValue(null, -1)),
            RangeWidening.Limits, CliValueKind.F8, CliValueKind.ManagedReference);

        Assert.Equal("[1,4]@-1 ?@-1", Show(joined.Stack));
    }

    [Fact]
    public void AStateHoldsAnotherWithTheSameRanges()
    {
        var state = State([R(0, 1)], Value(2, 3));

        Assert.True(state.Holds(State([R(0, 1)], Value(2, 3))));
        Assert.False(state.Holds(State([R(0, 2)], Value(2, 3))));
        Assert.False(state.Holds(State([R(0, 1)], Value(2, 4))));
    }
}
