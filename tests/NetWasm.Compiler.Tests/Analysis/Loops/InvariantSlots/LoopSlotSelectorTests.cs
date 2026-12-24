// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class LoopSlotSelectorTests
{
    private static readonly ShapedLoop Loop = new(10, 12, 20, [], false);

    private static LoopSlots Select(Dictionary<Slot, List<int>>? stores = null, LoopElementRanges? range = null,
        Slot[]? excluded = null, params CheckedSlotAccess[] accesses)
    {
        var selector = new LoopSlotSelector();
        return selector.Select(Loop, accesses, stores ?? [], range, new HashSet<Slot>(excluded ?? []));
    }

    private static LoopElementRanges Range(params Slot[] arrays) =>
        new([], 1, [.. arrays], ImmutableDictionary<int, ImmutableArray<CilInstruction>>.Empty);

    [Fact]
    public void TakesTheSlotsAccessedInTheLoopInOrder()
    {
        var chosen = Select(accesses:
        [
            new(1, (true, 9), false), new(2, (true, 8), false), new(10, (true, 1), false), new(11, (false, 2), true),
            new(20, (true, 1), false), new(21, (true, 7), false),
        ]);

        Assert.Equal([(false, 2), (true, 1)], chosen.Slots);
        Assert.Equal([(false, 2)], chosen.Addressed);
        Assert.Null(chosen.Ranges);
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    [InlineData(20, false)]
    [InlineData(21, true)]
    public void LeavesASlotTheLoopStores(int store, bool taken)
    {
        var chosen = Select(new() { [(true, 0)] = [1, store, 30] }, accesses: [new(11, (true, 0), false)]);

        Assert.Equal(taken, chosen.Slots.Length == 1);
    }

    [Fact]
    public void LeavesASlotStoredOnlyBeforeTheLoop() =>
        Assert.Single(Select(new() { [(true, 0)] = [1] }, accesses: [new(11, (true, 0), false)]).Slots);

    [Fact]
    public void AddsTheArraysOfTheRangeTest()
    {
        var chosen = Select(range: Range((false, 3), (true, 0)), accesses: [new(11, (true, 0), false)]);

        Assert.Equal([(false, 3), (true, 0)], chosen.Slots);
        Assert.NotNull(chosen.Ranges);
    }

    [Fact]
    public void LeavesTheRangeTestWhereAnArrayCannotBeTested()
    {
        var chosen = Select(range: Range((false, 3)), excluded: [(false, 3)]);

        Assert.Empty(chosen.Slots);
        Assert.Null(chosen.Ranges);
    }
}
