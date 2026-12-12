// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests;

// The default task scheduler's queue (CoreLib's RingQueue<T>): oldest first, growing past its first four slots with
// the oldest item anywhere in the ring, and giving up the item at either end by identity, which is how a wait that
// runs a queued task inline takes it back off the queue; see docs/corelib-runtime.md, "Queued tasks and waits".
public sealed class RingQueueTests
{
    [Fact]
    public void DequeuesInTheOrderItemsWereQueued()
    {
        var queue = new RingQueue<string>();
        foreach (var item in Items(3))
        {
            queue.Enqueue(item);
        }

        Assert.Equal(["0", "1", "2"], Drain(queue));
        Assert.False(queue.TryDequeue(out var none));
        Assert.Null(none);
    }

    [Fact]
    public void GrowsPastFourWithTheOldestItemAnywhereInTheRing()
    {
        var items = Items(9);
        var queue = new RingQueue<string>();
        queue.Enqueue(items[0]);
        queue.Enqueue(items[1]);
        queue.Enqueue(items[2]);
        Assert.True(queue.TryRemoveFirst(items[0]));
        Assert.True(queue.TryDequeue(out var second));
        Assert.Same(items[1], second);

        // The head is now the third slot of four, so these wrap around before the ring doubles.
        foreach (var item in items[3..])
        {
            queue.Enqueue(item);
        }

        Assert.Equal(7, queue.Count);
        Assert.Equal(["2", "3", "4", "5", "6", "7", "8"], Drain(queue));
    }

    [Fact]
    public void RemovesTheLastItemOnlyWhenItIsThatItem()
    {
        var items = Items(3);
        var queue = Queue(items);
        Assert.False(queue.TryRemoveLast(items[1]));
        Assert.False(queue.TryRemoveLast(new string('2', 1)));
        Assert.True(queue.TryRemoveLast(items[2]));
        Assert.False(queue.TryRemoveLast(items[2]));
        queue.Enqueue(items[2]);
        Assert.Equal(["0", "1", "2"], Drain(queue));
    }

    [Fact]
    public void RemovesTheFirstItemOnlyWhenItIsThatItem()
    {
        var items = Items(3);
        var queue = Queue(items);
        Assert.False(queue.TryRemoveFirst(items[1]));
        Assert.True(queue.TryRemoveFirst(items[0]));
        Assert.True(queue.TryRemoveFirst(items[1]));
        Assert.Equal(["2"], Drain(queue));
    }

    [Fact]
    public void LeavesAnItemBetweenOthersQueued()
    {
        var items = Items(3);
        var queue = Queue(items);
        Assert.False(queue.TryRemoveLast(items[1]));
        Assert.False(queue.TryRemoveFirst(items[1]));
        Assert.Equal(["0", "1", "2"], Drain(queue));
    }

    [Fact]
    public void AnEmptyQueueRemovesNothing()
    {
        var queue = new RingQueue<string>();
        Assert.False(queue.TryRemoveFirst("0"));
        Assert.False(queue.TryRemoveLast("0"));
        Assert.Equal(0, queue.Count);
        Assert.Throws<ArgumentNullException>(() => queue.Enqueue(null!));
    }

    [Fact]
    public void KeepsNoReferenceToAnItemThatLeft()
    {
        var queue = new RingQueue<object>();
        var left = LeaveEachWay(queue);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(left, item => Assert.False(item.IsAlive));
        Assert.Equal(2, queue.Count);
    }

    private static string[] Items(int count) =>
        [.. Enumerable.Range(0, count).Select(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture))];

    private static RingQueue<string> Queue(string[] items)
    {
        var queue = new RingQueue<string>();
        foreach (var item in items)
        {
            queue.Enqueue(item);
        }

        return queue;
    }

    private static List<string> Drain(RingQueue<string> queue)
    {
        var drained = new List<string>();
        while (queue.TryDequeue(out var item))
        {
            drained.Add(item);
        }

        return drained;
    }

    // Queues five objects and takes the first, the oldest and the last of them off each way the queue gives one up;
    // the frame that held them ends here, so only the queue could keep them alive.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference[] LeaveEachWay(RingQueue<object> queue)
    {
        var items = new object[5];
        for (var index = 0; index < items.Length; index++)
        {
            items[index] = new object();
            queue.Enqueue(items[index]);
        }

        Assert.True(queue.TryRemoveFirst(items[0]));
        Assert.True(queue.TryDequeue(out var dequeued));
        Assert.Same(items[1], dequeued);
        Assert.True(queue.TryRemoveLast(items[4]));
        return [new(items[0]), new(items[1]), new(items[4])];
    }
}
