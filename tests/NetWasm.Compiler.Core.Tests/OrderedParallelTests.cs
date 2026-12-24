// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

// Work run on all cores behaves as a loop in order: results keep their positions, and of
// the items that fail, the first one's failure is thrown.
public sealed class OrderedParallelTests
{
    [Theory]
    [InlineData(10)]
    [InlineData(500)]
    public void ResultsKeepTheirPositions(int count) =>
        Assert.Equal(Enumerable.Range(0, count).Select(index => index * 2), OrderedParallel.Map(count, index => index * 2));

    // Items are taken in blocks: whatever the count, against the block size and the cores, each runs once.
    [Theory]
    [InlineData(64)]
    [InlineData(1001)]
    [InlineData(100_003)]
    public void EveryItemRunsOnce(int count)
    {
        var runs = new int[count];

        OrderedParallel.For(count, index => Interlocked.Increment(ref runs[index]));

        Assert.All(runs, run => Assert.Equal(1, run));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(500)]
    public void TheFirstFailingItemsFailureIsThrown(int count)
    {
        var failure = Assert.Throws<InvalidOperationException>(() => OrderedParallel.For(count, index =>
        {
            if (index % 7 == 3) throw new InvalidOperationException($"item {index}");
        }));

        Assert.Equal("item 3", failure.Message);
    }

    // A few costly items run side by side, below the count at which Map starts to: each item here waits until both
    // have started, which items run in turn never do.
    [Fact]
    public void MapEachRunsTwoItemsSideBySide()
    {
        if (Environment.ProcessorCount == 1) return;
        using var bothStarted = new CountdownEvent(2);

        var results = OrderedParallel.MapEach(2, index =>
        {
            bothStarted.Signal();
            return bothStarted.Wait(TimeSpan.FromSeconds(30)) ? index * 2 : -1;
        });

        Assert.Equal([0, 2], results);
    }

    [Fact]
    public void MapEachKeepsPositionsAndThrowsTheFirstFailure()
    {
        Assert.Equal([0, 2, 4], OrderedParallel.MapEach(3, index => index * 2));
        var failure = Assert.Throws<InvalidOperationException>(() => OrderedParallel.MapEach(4, index =>
            index >= 1 ? throw new InvalidOperationException($"item {index}") : index));

        Assert.Equal("item 1", failure.Message);
    }
}
