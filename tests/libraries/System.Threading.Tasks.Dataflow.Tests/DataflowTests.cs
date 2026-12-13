// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#if COVERAGE
extern alias coverage;
using coverage::System.Threading.Tasks.Dataflow;
#else
using System.Threading.Tasks.Dataflow;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Threading.Tasks.Dataflow.Tests;

// TPL Dataflow's blocks on NetWasm.App. Every expected value is desktop .NET 11's, which the desktop lane checks
// against .NET's own System.Threading.Tasks.Dataflow. On NetWasm the blocks' tasks run one at a time on the reactor,
// so these tests never depend on two blocks running at once; with COVERAGE defined, they run against the port's
// source on desktop instead.
public sealed class DataflowTests
{
    // The survey's reproducer: a transform linked to an action, completion propagated along the link.
    [Test]
    public async Task TransformIntoActionPropagatesCompletion()
    {
        var results = new List<int>();
        var square = new TransformBlock<int, int>(x => x * x);
        var collect = new ActionBlock<int>(results.Add);
        square.LinkTo(collect, new DataflowLinkOptions { PropagateCompletion = true });
        for (var i = 1; i <= 5; i++)
        {
            await Assert.That(square.Post(i)).IsTrue();
        }
        square.Complete();
        await collect.Completion;

        await Assert.That(string.Join(",", results)).IsEqualTo("1,4,9,16,25");
        await Assert.That(square.Completion.IsCompletedSuccessfully).IsTrue();
        await Assert.That(square.Post(6)).IsFalse();
    }

    // Parallel async work finishes out of order; EnsureOrdered releases it in input order. On NetWasm the
    // awaits interleave on the reactor rather than running on separate threads.
    [Test]
    public async Task ParallelTransformKeepsInputOrder()
    {
        // The later items finish first; EnsureOrdered (the default) still releases them in input order.
        var transform = new TransformBlock<int, int>(
            async x =>
            {
                await Task.Delay(5 * (6 - x));
                return x * 10;
            },
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 4 });
        for (var i = 1; i <= 5; i++)
        {
            transform.Post(i);
        }
        transform.Complete();

        await Assert.That(string.Join(",", await Drain(transform))).IsEqualTo("10,20,30,40,50");
    }

    // With EnsureOrdered off, every item still arrives once (the order may differ, so the test sorts).
    [Test]
    public async Task UnorderedTransformDeliversEveryItem()
    {
        var transform = new TransformBlock<int, int>(
            async x =>
            {
                await Task.Yield();
                return -x;
            },
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 3, EnsureOrdered = false, MaxMessagesPerTask = 1 });
        for (var i = 1; i <= 6; i++)
        {
            transform.Post(i);
        }
        transform.Complete();

        var items = await Drain(transform);
        items.Sort();
        await Assert.That(string.Join(",", items)).IsEqualTo("-6,-5,-4,-3,-2,-1");
    }

    // TransformManyBlock's three delegate shapes: an enumerable, a task of one, and an async stream.
    [Test]
    public async Task TransformManyFlattensEnumerablesTasksAndAsyncStreams()
    {
        var sync = new TransformManyBlock<int, int>(x => Enumerable.Repeat(x, x));
        var task = new TransformManyBlock<int, string>(async x =>
        {
            await Task.Yield();
            return (IEnumerable<string>)new[] { "a" + x, "b" + x };
        });
        var stream = new TransformManyBlock<int, int>(Range);
        foreach (var block in new IDataflowBlock[] { sync, task, stream })
        {
            ((ITargetBlock<int>)block).Post(1);
            ((ITargetBlock<int>)block).Post(3);
            block.Complete();
        }

        await Assert.That(string.Join(",", await Drain(sync))).IsEqualTo("1,3,3,3");
        await Assert.That(string.Join(",", await Drain(task))).IsEqualTo("a1,b1,a3,b3");
        await Assert.That(string.Join(",", await Drain(stream))).IsEqualTo("0,0,1,2");

        static async IAsyncEnumerable<int> Range(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await Task.Yield();
                yield return i;
            }
        }
    }

    // BufferBlock's FIFO receive APIs, and a ReceiveAsync that completes when an item is posted later.
    [Test]
    public async Task BufferBlockReceivesInOrderAndWakesAPendingReceive()
    {
        var buffer = new BufferBlock<string>();
        var pending = buffer.ReceiveAsync();
        await Assert.That(pending.IsCompleted).IsFalse();

        buffer.Post("first");
        await Assert.That(await pending).IsEqualTo("first");

        buffer.Post("a");
        buffer.Post("bb");
        buffer.Post("ccc");
        await Assert.That(buffer.Count).IsEqualTo(3);
        // A filter tests only the item at the head of the queue.
        await Assert.That(buffer.TryReceive(item => item.Length == 2, out _)).IsFalse();
        await Assert.That(buffer.TryReceive(item => item.Length == 1, out var one)).IsTrue();
        await Assert.That(one).IsEqualTo("a");
        await Assert.That(buffer.TryReceiveAll(out var rest)).IsTrue();
        await Assert.That(string.Join(",", rest!)).IsEqualTo("bb,ccc");
        await Assert.That(buffer.TryReceiveAll(out _)).IsFalse();
    }

    // A full bounded block declines Post and postpones SendAsync until a receive frees room.
    [Test]
    public async Task BoundedCapacityPostponesSendsUntilThereIsRoom()
    {
        var buffer = new BufferBlock<int>(new DataflowBlockOptions { BoundedCapacity = 1 });
        await Assert.That(buffer.Post(1)).IsTrue();
        await Assert.That(buffer.Post(2)).IsFalse();

        var send = buffer.SendAsync(3);
        await Assert.That(send.IsCompleted).IsFalse();

        await Assert.That(buffer.Receive()).IsEqualTo(1);
        await Assert.That(await send).IsTrue();
        await Assert.That(await buffer.ReceiveAsync()).IsEqualTo(3);

        buffer.Complete();
        await Assert.That(await buffer.SendAsync(4)).IsFalse();
    }

    // An action block's bound counts items waiting and in flight; a postponed send runs once one finishes.
    [Test]
    public async Task BoundedActionBlockLimitsItsInput()
    {
        var gate = new TaskCompletionSource();
        var seen = new List<int>();
        var action = new ActionBlock<int>(
            async x =>
            {
                await gate.Task;
                seen.Add(x);
            },
            new ExecutionDataflowBlockOptions { BoundedCapacity = 2 });

        await Assert.That(action.Post(1)).IsTrue();
        await Assert.That(action.Post(2)).IsTrue();
        await Assert.That(action.Post(3)).IsFalse();
        var postponed = action.SendAsync(4);

        gate.SetResult();
        await Assert.That(await postponed).IsTrue();
        action.Complete();
        await action.Completion;

        await Assert.That(string.Join(",", seen)).IsEqualTo("1,2,4");
        await Assert.That(action.InputCount).IsEqualTo(0);
    }

    [Test]
    public async Task BoundedBlocksConsumeOffersTheyPostponed()
    {
        // Each block has room for one item, so the second offer is postponed and consumed once the first leaves.
        // JoinBlock's greedy bounded path is the method NetWasm's port restructures (JoinBlock.cs, NetWasm: comment).
        var buffer = new BufferBlock<int>(new DataflowBlockOptions { BoundedCapacity = 1 });
        var broadcast = new BroadcastBlock<int>(x => x, new DataflowBlockOptions { BoundedCapacity = 1 });
        var join = new JoinBlock<int, int>(new GroupingDataflowBlockOptions { BoundedCapacity = 1 });
        var left = new BufferBlock<int>();
        var right = new BufferBlock<int>();
        left.LinkTo(join.Target1);
        right.LinkTo(join.Target2);
        var log = new List<string>();
        for (var i = 1; i <= 3; i++)
        {
            var toBuffer = buffer.SendAsync(i);
            var toBroadcast = broadcast.SendAsync(i);
            left.Post(i);
            right.Post(-i);
            log.Add("buffer " + await buffer.ReceiveAsync());
            log.Add("join " + await join.ReceiveAsync());
            await Assert.That(await toBuffer).IsTrue();
            await Assert.That(await toBroadcast).IsTrue();
        }
        // A send completes when the broadcast accepts its value, which can be before the value becomes current;
        // completing the block and waiting for it settles the last value.
        broadcast.Complete();
        await broadcast.Completion;
        log.Add("broadcast " + await broadcast.ReceiveAsync());

        await Assert.That(string.Join("; ", log)).IsEqualTo(
            "buffer 1; join (1, -1); buffer 2; join (2, -2); buffer 3; join (3, -3); broadcast 3");
    }

    // SingleProducerConstrained selects the single-producer core (SpscTargetCore) instead of TargetCore.
    [Test]
    public async Task SingleProducerActionBlockRunsEveryItem()
    {
        var sum = 0;
        var action = new ActionBlock<int>(x => sum += x, new ExecutionDataflowBlockOptions { SingleProducerConstrained = true });
        for (var i = 1; i <= 100; i++)
        {
            action.Post(i);
        }
        action.Complete();
        await action.Completion;

        await Assert.That(sum).IsEqualTo(5050);
        await Assert.That(action.Post(1)).IsFalse();
    }

    // An exception in the single-producer core faults the block with that exception.
    [Test]
    public async Task SingleProducerActionBlockFaultsOnAnException()
    {
        var action = new ActionBlock<int>(
            x =>
            {
                if (x == 2)
                {
                    throw new InvalidOperationException("two");
                }
            },
            new ExecutionDataflowBlockOptions { SingleProducerConstrained = true });
        action.Post(1);
        action.Post(2);
        action.Post(3);

        var error = await CatchAsync<InvalidOperationException>(() => action.Completion);
        await Assert.That(error?.Message).IsEqualTo("two");
        await Assert.That(action.Completion.IsFaulted).IsTrue();
    }

    // Each linked target gets its own clone of a broadcast message.
    [Test]
    public async Task BroadcastBlockOffersEachMessageToEveryTarget()
    {
        var broadcast = new BroadcastBlock<int[]>(array => (int[])array.Clone());
        var first = new BufferBlock<int[]>();
        var second = new BufferBlock<int[]>();
        broadcast.LinkTo(first, new DataflowLinkOptions { PropagateCompletion = true });
        broadcast.LinkTo(second, new DataflowLinkOptions { PropagateCompletion = true });

        var original = new[] { 1, 2 };
        broadcast.Post(original);
        broadcast.Complete();

        var a = await first.ReceiveAsync();
        var b = await second.ReceiveAsync();
        await Assert.That(string.Join(",", a)).IsEqualTo("1,2");
        await Assert.That(ReferenceEquals(a, b)).IsFalse();
        await Assert.That(ReferenceEquals(a, original)).IsFalse();
    }

    // A broadcast block keeps only its latest value and lets it be received again and again.
    [Test]
    public async Task BroadcastBlockKeepsOnlyTheLatestValue()
    {
        var broadcast = new BroadcastBlock<int>(null);
        broadcast.Post(1);
        broadcast.Post(2);
        broadcast.Complete();
        await broadcast.Completion;

        await Assert.That(await broadcast.ReceiveAsync()).IsEqualTo(2);
        await Assert.That(broadcast.TryReceive(null, out var again)).IsTrue();
        await Assert.That(again).IsEqualTo(2);
        await Assert.That(((IReceivableSourceBlock<int>)broadcast).TryReceiveAll(out var all)).IsTrue();
        await Assert.That(string.Join(",", all!)).IsEqualTo("2");

        var bounded = new BroadcastBlock<int>(x => x, new DataflowBlockOptions { BoundedCapacity = 1 });
        var late = new BufferBlock<int>();
        bounded.Post(5);
        bounded.LinkTo(late);
        await Assert.That(await late.ReceiveAsync()).IsEqualTo(5);
    }

    // A write-once block keeps its first value forever, for every receive and every later link.
    [Test]
    public async Task WriteOnceBlockAcceptsOnlyTheFirstValue()
    {
        var once = new WriteOnceBlock<string>(null);
        await Assert.That(once.Post("first")).IsTrue();
        await Assert.That(once.Post("second")).IsFalse();
        await once.Completion;

        await Assert.That(await once.ReceiveAsync()).IsEqualTo("first");
        await Assert.That(once.Receive()).IsEqualTo("first");
        await Assert.That(((IReceivableSourceBlock<string>)once).TryReceiveAll(out var all)).IsTrue();
        await Assert.That(all!.Count).IsEqualTo(1);

        var late = new BufferBlock<string>();
        once.LinkTo(late);
        await Assert.That(await late.ReceiveAsync()).IsEqualTo("first");
    }

    // Batches of the batch size, and a short last batch when the block completes.
    [Test]
    public async Task GreedyBatchBlockGroupsAndFlushesOnCompletion()
    {
        var batch = new BatchBlock<int>(3);
        for (var i = 1; i <= 7; i++)
        {
            batch.Post(i);
        }
        await Assert.That(batch.OutputCount).IsEqualTo(2);
        batch.Complete();

        var batches = await Drain(batch);
        await Assert.That(string.Join("|", batches.Select(b => string.Join(",", b)))).IsEqualTo("1,2,3|4,5,6|7");
        await Assert.That(batch.BatchSize).IsEqualTo(3);
    }

    // TriggerBatch emits what has arrived so far without waiting for a full batch.
    [Test]
    public async Task TriggerBatchReleasesAPartialBatch()
    {
        var batch = new BatchBlock<int>(10);
        batch.Post(1);
        batch.Post(2);
        batch.TriggerBatch();

        await Assert.That(string.Join(",", await batch.ReceiveAsync())).IsEqualTo("1,2");
    }

    // A non-greedy batch block only postpones offers until it can reserve a whole batch at once.
    [Test]
    public async Task NonGreedyBatchBlockWaitsForAFullBatch()
    {
        var batch = new BatchBlock<int>(2, new GroupingDataflowBlockOptions { Greedy = false });
        var left = new BufferBlock<int>();
        var right = new BufferBlock<int>();
        left.LinkTo(batch);
        right.LinkTo(batch);

        left.Post(1);
        await Task.Delay(20);
        await Assert.That(batch.OutputCount).IsEqualTo(0);

        right.Post(2);
        var pair = await batch.ReceiveAsync();
        Array.Sort(pair);
        await Assert.That(string.Join(",", pair)).IsEqualTo("1,2");
    }

    // Greedy joins of two and three inputs pair messages in the order each target got them.
    [Test]
    public async Task JoinBlocksPairMessagesInArrivalOrder()
    {
        var join = new JoinBlock<int, string>();
        join.Target1.Post(1);
        join.Target1.Post(2);
        join.Target2.Post("one");
        join.Target2.Post("two");
        join.Complete();

        await Assert.That(string.Join(",", (await Drain(join)).Select(t => t.Item1 + "=" + t.Item2))).IsEqualTo("1=one,2=two");

        var three = new JoinBlock<int, char, bool>();
        three.Target1.Post(7);
        three.Target2.Post('x');
        three.Target3.Post(true);
        await Assert.That(await three.ReceiveAsync()).IsEqualTo((7, 'x', true).ToTuple());
    }

    // A non-greedy join leaves a message with its source until the other input has one too.
    [Test]
    public async Task NonGreedyJoinTakesBothMessagesTogether()
    {
        var join = new JoinBlock<int, int>(new GroupingDataflowBlockOptions { Greedy = false });
        var left = new BufferBlock<int>();
        var right = new BufferBlock<int>();
        left.LinkTo(join.Target1);
        right.LinkTo(join.Target2);

        left.Post(10);
        await Task.Delay(20);
        await Assert.That(join.OutputCount).IsEqualTo(0);
        await Assert.That(left.Count).IsEqualTo(1);

        right.Post(20);
        await Assert.That(await join.ReceiveAsync()).IsEqualTo(Tuple.Create(10, 20));
        await Assert.That(left.Count).IsEqualTo(0);
    }

    // A batched join's batch size counts messages across all its targets.
    [Test]
    public async Task BatchedJoinBlockCountsMessagesAcrossTargets()
    {
        var join = new BatchedJoinBlock<int, string>(3);
        join.Target1.Post(1);
        join.Target2.Post("a");
        join.Target1.Post(2);
        var batch = await join.ReceiveAsync();
        await Assert.That(string.Join(",", batch.Item1)).IsEqualTo("1,2");
        await Assert.That(string.Join(",", batch.Item2)).IsEqualTo("a");

        var three = new BatchedJoinBlock<int, int, int>(2);
        three.Target3.Post(3);
        three.Target3.Post(4);
        var triple = await three.ReceiveAsync();
        await Assert.That(triple.Item1.Count + triple.Item2.Count).IsEqualTo(0);
        await Assert.That(string.Join(",", triple.Item3)).IsEqualTo("3,4");
    }

    // Link predicates, MaxMessages, disposing a link and Append = false.
    [Test]
    public async Task LinksFilterLimitAndUnlink()
    {
        var source = new BufferBlock<int>();
        var evens = new BufferBlock<int>();
        var odds = new BufferBlock<int>();
        source.LinkTo(evens, x => x % 2 == 0);
        var oddLink = source.LinkTo(odds, new DataflowLinkOptions { MaxMessages = 2 }, x => x % 2 == 1);

        for (var i = 1; i <= 8; i++)
        {
            source.Post(i);
        }
        await WaitUntil(() => evens.Count == 2 && odds.Count == 2);

        // The odd link is spent after two messages, and no other link takes 5, so 5 holds up the queue: a source
        // offers only the message at its head.
        await Task.Delay(20);
        await Assert.That(Take(evens)).IsEqualTo("2,4");
        await Assert.That(Take(odds)).IsEqualTo("1,3");
        await Assert.That(source.Count).IsEqualTo(4);

        oddLink.Dispose();
        var late = new BufferBlock<int>();
        source.LinkTo(late, new DataflowLinkOptions { Append = false });
        await Assert.That(await late.ReceiveAsync()).IsEqualTo(5);
        await Assert.That(await late.ReceiveAsync()).IsEqualTo(6);
    }

    // An exception in a transform faults the block, and PropagateCompletion faults the linked target.
    [Test]
    public async Task AFaultPropagatesAlongLinks()
    {
        var transform = new TransformBlock<int, int>(x => x == 3 ? throw new InvalidOperationException("bad item") : x);
        var target = new BufferBlock<int>();
        transform.LinkTo(target, new DataflowLinkOptions { PropagateCompletion = true });
        for (var i = 1; i <= 4; i++)
        {
            transform.Post(i);
        }

        var own = await CatchAsync<InvalidOperationException>(() => transform.Completion);
        await Assert.That(own?.Message).IsEqualTo("bad item");
        var propagated = await CatchAsync<AggregateException>(() => target.Completion);
        await Assert.That(propagated?.InnerException?.Message).IsEqualTo("bad item");
        await Assert.That(transform.Post(5)).IsFalse();
    }

    // IDataflowBlock.Fault completes a block with the given exception and drops its buffered items.
    [Test]
    public async Task FaultingABlockFromOutsideCompletesItWithTheException()
    {
        var buffer = new BufferBlock<int>();
        buffer.Post(1);
        ((IDataflowBlock)buffer).Fault(new TimeoutException("outside"));

        var error = await CatchAsync<TimeoutException>(() => buffer.Completion);
        await Assert.That(error?.Message).IsEqualTo("outside");
        await Assert.That(buffer.Count).IsEqualTo(0);
    }

    // A canceled block finishes the item in flight, drops the rest and completes canceled.
    [Test]
    public async Task CancellationStopsABlockAndDropsItsInput()
    {
        using var cancellation = new CancellationTokenSource();
        var gate = new TaskCompletionSource();
        var ran = 0;
        var action = new ActionBlock<int>(
            async _ =>
            {
                ran++;
                await gate.Task;
            },
            new ExecutionDataflowBlockOptions { CancellationToken = cancellation.Token });
        action.Post(1);
        action.Post(2);
        await WaitUntil(() => ran == 1);

        await cancellation.CancelAsync();
        gate.SetResult();

        var canceled = await CatchAsync<OperationCanceledException>(() => action.Completion);
        await Assert.That(canceled is not null).IsTrue();
        await Assert.That(action.Completion.IsCanceled).IsTrue();
        await Assert.That(ran).IsEqualTo(1);
        await Assert.That(action.Post(3)).IsFalse();

        var precanceled = new BufferBlock<int>(new DataflowBlockOptions { CancellationToken = cancellation.Token });
        await Assert.That(precanceled.Post(1)).IsFalse();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => precanceled.Completion) is not null).IsTrue();
    }

    // An async action's faulted task faults the block with the task's exception.
    [Test]
    public async Task AsyncActionBlockFaultsWithTheTasksException()
    {
        var action = new ActionBlock<int>(async x =>
        {
            await Task.Yield();
            throw new FormatException("async " + x);
        });
        action.Post(7);

        var error = await CatchAsync<FormatException>(() => action.Completion);
        await Assert.That(error?.Message).IsEqualTo("async 7");
    }

    // The asynchronous receive helpers: availability, timeout, cancellation, ReceiveAllAsync and an empty completed source.
    [Test]
    public async Task ReceiveAsyncOutputAvailableAndReceiveAllAsync()
    {
        var buffer = new BufferBlock<int>();
        var available = buffer.OutputAvailableAsync();
        await Assert.That(available.IsCompleted).IsFalse();
        buffer.Post(1);
        await Assert.That(await available).IsTrue();

        var timeout = await CatchAsync<TimeoutException>(async () =>
        {
            await buffer.ReceiveAsync();
            await buffer.ReceiveAsync(TimeSpan.FromMilliseconds(10));
        });
        await Assert.That(timeout is not null).IsTrue();

        using var cancellation = new CancellationTokenSource();
        var canceledReceive = buffer.ReceiveAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => canceledReceive) is not null).IsTrue();

        buffer.Post(2);
        buffer.Post(3);
        buffer.Complete();
        var streamed = new List<int>();
        await foreach (var item in buffer.ReceiveAllAsync())
        {
            streamed.Add(item);
        }
        await Assert.That(string.Join(",", streamed)).IsEqualTo("2,3");
        await Assert.That(await buffer.OutputAvailableAsync()).IsFalse();

        var empty = await CatchAsync<InvalidOperationException>(() => buffer.ReceiveAsync());
        await Assert.That(empty is not null).IsTrue();
    }

    // Synchronous Receive returns an available item at once; waiting for one is where NetWasm differs.
    [Test]
    public async Task SynchronousReceiveTakesAnAvailableItem()
    {
        var buffer = new BufferBlock<int>();
        buffer.Post(42);
        await Assert.That(buffer.Receive(TimeSpan.FromSeconds(1))).IsEqualTo(42);

        // NetWasm runs one reactor: a synchronous wait for an item that has not arrived would block the only thread
        // that could post it, so it throws, as Task.Wait does there (.NET's rule for single-threaded WebAssembly).
        // Desktop waits for the timeout.
#if NETWASM
        var blocked = Catch<PlatformNotSupportedException>(() => buffer.Receive(TimeSpan.FromMilliseconds(10)));
#else
        var blocked = Catch<TimeoutException>(() => buffer.Receive(TimeSpan.FromMilliseconds(10)));
#endif
        await Assert.That(blocked is not null).IsTrue();
    }

    // Choose runs the action of the first source to offer data and takes nothing from the others.
    [Test]
    public async Task ChooseRunsTheBranchOfTheFirstSourceWithData()
    {
        var numbers = new BufferBlock<int>();
        var words = new BufferBlock<string>();
        var chosen = "";
        words.Post("hello");

        var index = await DataflowBlock.Choose(numbers, n => chosen = "number " + n, words, w => chosen = "word " + w);
        await Assert.That(index).IsEqualTo(1);
        await Assert.That(chosen).IsEqualTo("word hello");

        var flags = new BufferBlock<bool>();
        var pending = DataflowBlock.Choose(numbers, n => chosen = "number " + n, words, w => chosen = "word " + w, flags, f => chosen = "flag " + f);
        await Assert.That(pending.IsCompleted).IsFalse();
        flags.Post(true);
        await Assert.That(await pending).IsEqualTo(2);
        await Assert.That(chosen).IsEqualTo("flag True");
        await Assert.That(numbers.Count + words.Count).IsEqualTo(0);
    }

    // Encapsulate presents a two-block pipeline as one propagator block.
    [Test]
    public async Task EncapsulateJoinsATargetAndASource()
    {
        var parse = new TransformBlock<string, int>(int.Parse);
        var doubled = new TransformBlock<int, int>(x => x * 2);
        parse.LinkTo(doubled, new DataflowLinkOptions { PropagateCompletion = true });
        var pipeline = DataflowBlock.Encapsulate(parse, doubled);

        pipeline.Post("21");
        pipeline.Complete();
        await Assert.That(await pipeline.ReceiveAsync()).IsEqualTo(42);
        await pipeline.Completion;
        await Assert.That(pipeline.Completion.IsCompletedSuccessfully).IsTrue();
    }

    // AsObservable pushes a block's output to an IObserver; AsObserver posts an observer's input to a block.
    [Test]
    public async Task ObservableAndObserverAdapters()
    {
        var buffer = new BufferBlock<int>();
        var observer = new Recorder();
        using (buffer.AsObservable().Subscribe(observer))
        {
            buffer.Post(1);
            buffer.Post(2);
            buffer.Complete();
            await observer.Done.Task;
        }
        await Assert.That(string.Join(",", observer.Items)).IsEqualTo("1,2");

        var target = new BufferBlock<int>();
        var asObserver = target.AsObserver();
        asObserver.OnNext(5);
        asObserver.OnCompleted();
        await Assert.That(await target.ReceiveAsync()).IsEqualTo(5);
        await target.Completion;
    }

    // NullTarget accepts and discards every message, so a source linked to it drains.
    [Test]
    public async Task NullTargetAcceptsEverything()
    {
        var sink = DataflowBlock.NullTarget<int>();
        await Assert.That(sink.Post(1)).IsTrue();
        var source = new BufferBlock<int>();
        source.LinkTo(sink);
        source.Post(2);
        source.Complete();
        await source.Completion;
        await Assert.That(source.Count).IsEqualTo(0);
    }

    // A custom TaskScheduler from the options runs the blocks' work; each block keeps its own order.
    [Test]
    public async Task ExclusiveSchedulerRunsBlocksOneAtATime()
    {
        var pair = new ConcurrentExclusiveSchedulerPair();
        var log = new List<string>();
        var options = new ExecutionDataflowBlockOptions { TaskScheduler = pair.ExclusiveScheduler, MaxMessagesPerTask = 1 };
        var a = new ActionBlock<int>(x => log.Add("a" + x), options);
        var b = new ActionBlock<int>(x => log.Add("b" + x), options);
        for (var i = 1; i <= 3; i++)
        {
            a.Post(i);
            b.Post(i);
        }
        a.Complete();
        b.Complete();
        await Task.WhenAll(a.Completion, b.Completion);

        await Assert.That(log.Count).IsEqualTo(6);
        await Assert.That(string.Join(",", log.Where(x => x[0] == 'a'))).IsEqualTo("a1,a2,a3");
        await Assert.That(string.Join(",", log.Where(x => x[0] == 'b'))).IsEqualTo("b1,b2,b3");
    }

    // ToString uses NameFormat ({0} the type name, {1} the block id).
    [Test]
    public async Task BlockNamesFollowNameFormat()
    {
        var named = new BufferBlock<int>(new DataflowBlockOptions { NameFormat = "{0}" });
        await Assert.That(named.ToString()).IsEqualTo("BufferBlock`1");
        // A format naming an argument past {1} shows the FormatException's message instead (a resource key on
        // NetWasm, which sets UseSystemResourceKeys).
        var bad = new ActionBlock<int>(_ => { }, new ExecutionDataflowBlockOptions { NameFormat = "{2}" });
        await Assert.That(bad.ToString()).IsEqualTo(Catch<FormatException>(() => string.Format("{2}", "a", 1))!.Message);
        await Assert.That(new DataflowBlockOptions().NameFormat).IsEqualTo("{0} Id={1}");
    }

    // Argument checks of the options, constructors, message headers and OfferMessage.
    [Test]
    public async Task OptionsAndHeadersValidateTheirArguments()
    {
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 0 }) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new DataflowBlockOptions { BoundedCapacity = 0 }) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new DataflowBlockOptions { MaxMessagesPerTask = -2 }) is not null).IsTrue();
        await Assert.That(Catch<ArgumentNullException>(() => new DataflowBlockOptions { TaskScheduler = null! }) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new GroupingDataflowBlockOptions { MaxNumberOfGroups = 0 }) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new DataflowLinkOptions { MaxMessages = 0 }) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new BatchBlock<int>(5, new GroupingDataflowBlockOptions { BoundedCapacity = 2 })) is not null).IsTrue();
        await Assert.That(Catch<ArgumentException>(() => new BatchedJoinBlock<int, int>(2, new GroupingDataflowBlockOptions { Greedy = false })) is not null).IsTrue();
        await Assert.That(Catch<ArgumentException>(() => new DataflowMessageHeader(0)) is not null).IsTrue();
        await Assert.That(Catch<ArgumentNullException>(() => new ActionBlock<int>((Action<int>)null!)) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new BufferBlock<int>().Receive(TimeSpan.FromMilliseconds(-2))) is not null).IsTrue();

        var header = new DataflowMessageHeader(5);
        await Assert.That(header.IsValid).IsTrue();
        await Assert.That(header.Id).IsEqualTo(5L);
        await Assert.That(default(DataflowMessageHeader).IsValid).IsFalse();
        await Assert.That(header == new DataflowMessageHeader(5)).IsTrue();
        await Assert.That(header.Equals((object)new DataflowMessageHeader(6))).IsFalse();
        await Assert.That(header.GetHashCode()).IsEqualTo(new DataflowMessageHeader(5).GetHashCode());

        var target = (ITargetBlock<int>)new BufferBlock<int>();
        await Assert.That(Catch<ArgumentException>(() => target.OfferMessage(default, 1, null, false)) is not null).IsTrue();
        await Assert.That(Catch<ArgumentException>(() => target.OfferMessage(header, 1, null, true)) is not null).IsTrue();
    }

    // The reservation protocol directly: a reserved message is released or consumed only by its holder.
    [Test]
    public async Task ReservationsHoldAMessageForOneTarget()
    {
        var source = new BufferBlock<int>();
        source.Post(9);
        var holder = new Holder();
        var target2 = new Holder();
        source.LinkTo(holder);
        await WaitUntil(() => holder.Header.IsValid);

        var header = holder.Header;
        await Assert.That(header.IsValid).IsTrue();
        await Assert.That(((ISourceBlock<int>)source).ReserveMessage(header, holder)).IsTrue();
        await Assert.That(Catch<InvalidOperationException>(() => ((ISourceBlock<int>)source).ReleaseReservation(header, target2)) is not null).IsTrue();
        await Assert.That(((ISourceBlock<int>)source).ConsumeMessage(header, holder, out var consumed)).IsEqualTo(9);
        await Assert.That(consumed).IsTrue();
        await Assert.That(source.Count).IsEqualTo(0);
    }

    private static async Task<List<T>> Drain<T>(IReceivableSourceBlock<T> source)
    {
        var items = new List<T>();
        while (await source.OutputAvailableAsync())
        {
            while (source.TryReceive(out var item))
            {
                items.Add(item);
            }
        }
        await source.Completion;
        return items;
    }

    // Waits for work another block does on its own task: on desktop that task may run on another thread.
    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var attempt = 0; !condition(); attempt++)
        {
            if (attempt == 5000)
            {
                throw new TimeoutException("The condition did not become true.");
            }
            await Task.Delay(1);
        }
    }

    private static string Take(BufferBlock<int> block) =>
        block.TryReceiveAll(out var items) ? string.Join(",", items) : "";

    private static TException? Catch<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }
        return null;
    }

    private static async Task<TException?> CatchAsync<TException>(Func<Task> action)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException exception)
        {
            return exception;
        }
        return null;
    }

    private sealed class Recorder : IObserver<int>
    {
        public List<int> Items { get; } = new();
        public TaskCompletionSource Done { get; } = new();
        public void OnCompleted() => Done.TrySetResult();
        public void OnError(Exception error) => Done.TrySetException(error);
        public void OnNext(int value) => Items.Add(value);
    }

    // A target that postpones every offer, so the test can reserve and consume the message itself.
    private sealed class Holder : ITargetBlock<int>
    {
        public DataflowMessageHeader Header { get; private set; }
        public Task Completion => Task.CompletedTask;
        public void Complete() { }
        public void Fault(Exception exception) { }

        public DataflowMessageStatus OfferMessage(DataflowMessageHeader messageHeader, int messageValue, ISourceBlock<int>? source, bool consumeToAccept)
        {
            Header = messageHeader;
            return DataflowMessageStatus.Postponed;
        }
    }
}
