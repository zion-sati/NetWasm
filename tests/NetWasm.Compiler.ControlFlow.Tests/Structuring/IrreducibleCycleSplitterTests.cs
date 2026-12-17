// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class IrreducibleCycleSplitterTests
{
    // 0 enters the cycle between 1 and 2 at both. Copying 2 (2 instructions) is cheaper than copying 1 (5), so 1 stays the
    // header and 0's branch to 2 goes to 2's copy, which branches back to 1 and out to 3 as 2 does, in 2's order.
    [Fact]
    public void CopiesTheCheaperEntryOfATwoEntryCycle()
    {
        var split = Split(0, [[1, 2], [2], [1, 3], []], instructions: [1, 5, 2, 1]);

        Assert.NotNull(split);
        Assert.Equal([0, 1, 2, 3, 2], split.Origins);
        Assert.Equal([1, 4], split.Successors[0]);
        Assert.Equal([1, 3], split.Successors[4]);
        Assert.Equal([2], split.Successors[1]);
        Assert.Equal([1, 3], split.Successors[2]);
        AssertReducible(split);
    }

    // Each entry but the header gets its own copy of what it reaches before the header, inner blocks included. Every
    // header copies three instructions here, so the lowest numbered entry is the header.
    [Fact]
    public void CopiesWhatEachOtherEntryReachesBeforeTheHeader()
    {
        // 0 enters the cycle 1 -> 2 -> 3 -> 1 at all three blocks.
        var split = Split(0, [[1, 2, 3], [2], [3], [1, 4], []], instructions: [1, 1, 1, 1, 1]);

        Assert.NotNull(split);
        // 2's copy runs on to a copy of 3, and 3 gets a copy of its own.
        Assert.Equal([0, 1, 2, 3, 4, 2, 3, 3], split.Origins);
        Assert.Equal([1, 5, 7], split.Successors[0]);
        Assert.Equal([6], split.Successors[5]);
        Assert.Equal([1, 4], split.Successors[6]);
        Assert.Equal([1, 4], split.Successors[7]);
        AssertReducible(split);
    }

    // A loop whose body is entered at two blocks: the outer loop has one entry, its body a cycle with two.
    [Fact]
    public void SplitsACycleNestedInALoop()
    {
        // 1 is the loop's header; 1 enters the cycle between 2 and 3 at both; 3 goes back to 1 through 4, or out to 5.
        var split = Split(0, [[1], [2, 3, 5], [3], [2, 4], [1], []], instructions: [1, 1, 3, 1, 1, 1]);

        Assert.NotNull(split);
        Assert.Equal(7, split.Origins.Length);
        AssertReducible(split);
    }

    [Fact]
    public void LeavesAReducibleGraphAsItIs()
    {
        var split = Split(0, [[1], [2, 3], [1], []], instructions: [1, 1, 1, 1]);

        Assert.NotNull(split);
        Assert.Equal([0, 1, 2, 3], split.Origins);
    }

    // Copying more than the budget's instructions keeps the dispatcher.
    [Fact]
    public void RefusesACycleOverTheBudget()
    {
        var large = IrreducibleCycleSplitter.MaxCopiedInstructions + 1;

        Assert.Null(Split(0, [[1, 2], [2], [1, 3], []], instructions: [1, large, large, 1]));
        Assert.NotNull(Split(0, [[1, 2], [2], [1, 3], []], instructions: [1, large, IrreducibleCycleSplitter.MaxCopiedInstructions, 1]));
    }

    // A block entered with values on the stack is not copied: the other entry is the header then, and when both would have
    // to be copied the dispatcher stays.
    [Fact]
    public void DoesNotCopyABlockEnteredWithValues()
    {
        var split = Split(0, [[1, 2], [2], [1, 3], []], instructions: [1, 5, 2, 1], entersWithValues: [false, false, true, false]);

        Assert.NotNull(split);
        Assert.Equal([0, 1, 2, 3, 1], split.Origins);
        Assert.Null(Split(0, [[1, 2], [2], [1, 3], []], instructions: [1, 5, 2, 1], entersWithValues: [false, true, true, false]));
    }

    [Fact]
    public void RefusesACycleWithTooManyEntries()
    {
        var count = IrreducibleCycleSplitter.MaxEntries + 1;
        // 0 enters a ring of count blocks at each of them; the last block also leaves the ring.
        var successors = new List<int[]> { Enumerable.Range(1, count).ToArray() };
        for (var block = 1; block <= count; block++)
        {
            successors.Add(block == count ? [1, count + 1] : [block + 1]);
        }
        successors.Add([]);

        Assert.Null(Split(0, [.. successors], instructions: [.. Enumerable.Repeat(1, count + 2)]));
    }

    // A component that holds the graph's entry is entered there alone: whatever branches into it from outside would be
    // reached from the entry, so would be in it too. Here the entry heads a loop around a cycle entered at two blocks,
    // which is split as it would be at any depth.
    [Fact]
    public void TakesTheEntryAsTheOnlyEntryOfItsComponent()
    {
        // 0 enters the cycle between 1 and 2 at both; 2 goes back to 0 through 3, or out to 4.
        var split = Split(0, [[1, 2], [2], [1, 3], [0, 4], []], instructions: [1, 5, 2, 1, 1]);

        Assert.NotNull(split);
        Assert.Equal([0, 1, 2, 3, 4, 2], split.Origins);
        Assert.Equal([1, 5], split.Successors[0]);
        Assert.Equal([1, 3], split.Successors[5]);
        AssertReducible(split);
    }

    // Finding the loop nesting forest visits each node once for each component it nests in, so a graph whose cycles
    // nest deeper than MaxDepth keeps its dispatcher, split or not.
    [Fact]
    public void RefusesCyclesNestedTooDeep()
    {
        var depth = IrreducibleCycleSplitter.MaxDepth;

        Assert.Null(Split(0, NestedLoops(depth + 1), instructions: [.. Enumerable.Repeat(1, depth + 4)]));
        Assert.NotNull(Split(0, NestedLoops(depth), instructions: [.. Enumerable.Repeat(1, depth + 3)]));

        // 0 enters loop headers 1..depth in turn; depth + 1 branches back to each of them and out to depth + 2.
        static int[][] NestedLoops(int depth) =>
        [
            [1],
            .. Enumerable.Range(1, depth).Select(header => new[] { header + 1 }),
            [.. Enumerable.Range(1, depth), depth + 2],
            [],
        ];
    }

    [Fact]
    public void RejectsARequestWithoutACountForEachBlock() =>
        Assert.Throws<ArgumentException>(() => new IrreducibleCycleSplitter().Split(new(
            0,
            [[1], []],
            [1],
            [false, false])));

    private static IrreducibleCycleSplit? Split(
        int entry,
        int[][] successors,
        int[] instructions,
        bool[]? entersWithValues = null) =>
        new IrreducibleCycleSplitter().Split(new(
            entry,
            [.. successors.Select(targets => ImmutableArray.Create(targets))],
            [.. instructions],
            [.. entersWithValues ?? new bool[successors.Length]]));

    // Splitting the split graph again changes nothing: every cycle in it has one entry.
    private static void AssertReducible(IrreducibleCycleSplit split)
    {
        var again = new IrreducibleCycleSplitter().Split(new(
            0,
            split.Successors,
            [.. Enumerable.Repeat(1, split.Successors.Length)],
            [.. new bool[split.Successors.Length]]));

        Assert.NotNull(again);
        Assert.Equal(split.Successors.Length, again.Origins.Length);
    }
}
