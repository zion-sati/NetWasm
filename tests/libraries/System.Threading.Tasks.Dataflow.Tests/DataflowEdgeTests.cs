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

// The blocks' less common modes: bounded and non-greedy grouping, reordering of parallel output, postponed sends,
// reservations, observers and the ways each block completes. Expected values are desktop .NET 11's.
public sealed class DataflowEdgeTests
{
    // Parallel TransformManyBlock reorders each delegate shape's output to input order (the reordering paths).
    [Test]
    public async Task ParallelTransformManyKeepsInputOrder()
    {
        var sync = new TransformManyBlock<int, string>(
            x =>
            {
                Thread.SpinWait(1000 * (4 - x));
                return new[] { x + "a", x + "b" };
            },
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 3 });
        var task = new TransformManyBlock<int, string>(
            async x =>
            {
                await Task.Delay(4 * (4 - x));
                return (IEnumerable<string>)new[] { "t" + x };
            },
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 3 });
        var stream = new TransformManyBlock<int, string>(
            x => Stream(x),
            new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 3 });
        foreach (var block in new[] { sync, task, stream })
        {
            for (var i = 1; i <= 3; i++)
            {
                block.Post(i);
            }
            block.Complete();
        }

        await Assert.That(string.Join(",", await Drain(sync))).IsEqualTo("1a,1b,2a,2b,3a,3b");
        await Assert.That(string.Join(",", await Drain(task))).IsEqualTo("t1,t2,t3");
        await Assert.That(string.Join(",", await Drain(stream))).IsEqualTo("s1,s1,s2,s2,s3,s3");

        static async IAsyncEnumerable<string> Stream(int x)
        {
            await Task.Delay(4 * (4 - x));
            yield return "s" + x;
            await Task.Yield();
            yield return "s" + x;
        }
    }

    // Unordered parallel TransformManyBlock, including the bounded variant, delivers every output item.
    [Test]
    public async Task UnorderedParallelTransformManyDeliversEveryItem()
    {
        var options = new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 2, EnsureOrdered = false };
        var sync = new TransformManyBlock<int, int>(x => new[] { x, x * 10 }, options);
        var stream = new TransformManyBlock<int, int>(x => Pair(x), options);
        var bounded = new TransformManyBlock<int, int>(x => new[] { x, -x }, new ExecutionDataflowBlockOptions { BoundedCapacity = 2, MaxDegreeOfParallelism = 2, EnsureOrdered = false });
        // Bounded capacity counts output items too, so each block is drained while it is fed.
        foreach (var (block, expected) in new[] { (sync, "1,2,3,10,20,30"), (stream, "1,2,3,10,20,30"), (bounded, "-3,-2,-1,1,2,3") })
        {
            var drained = Drain(block);
            for (var i = 1; i <= 3; i++)
            {
                await Assert.That(await block.SendAsync(i)).IsTrue();
            }
            block.Complete();
            await Assert.That(Sorted(await drained)).IsEqualTo(expected);
        }

        static async IAsyncEnumerable<int> Pair(int x)
        {
            yield return x;
            await Task.Yield();
            yield return x * 10;
        }
    }

    // A null enumerable produces no items; a throwing task or async stream faults the block.
    [Test]
    public async Task TransformManyFaultsAndSkipsNullResults()
    {
        var nulls = new TransformManyBlock<int, int>(x => x == 2 ? null! : new[] { x });
        nulls.Post(1);
        nulls.Post(2);
        nulls.Post(3);
        nulls.Complete();
        await Assert.That(string.Join(",", await Drain(nulls))).IsEqualTo("1,3");

        var faulting = new TransformManyBlock<int, int>(async x =>
        {
            await Task.Yield();
            if (x == 2)
            {
                throw new InvalidOperationException("many");
            }
            return (IEnumerable<int>)new[] { x };
        });
        faulting.Post(1);
        faulting.Post(2);
        var error = await CatchAsync<InvalidOperationException>(() => faulting.Completion);
        await Assert.That(error?.Message).IsEqualTo("many");

        var throwingStream = new TransformManyBlock<int, int>(x => Broken(x));
        throwingStream.Post(5);
        var streamError = await CatchAsync<FormatException>(() => throwingStream.Completion);
        await Assert.That(streamError?.Message).IsEqualTo("stream 5");

        static async IAsyncEnumerable<int> Broken(int x)
        {
            yield return x;
            await Task.Yield();
            throw new FormatException("stream " + x);
        }
    }

    // A bounded greedy batch block consumes postponed offers as batches leave; MaxNumberOfGroups ends it.
    [Test]
    public async Task GreedyBoundedBatchBlockConsumesPostponedOffers()
    {
        var batch = new BatchBlock<int>(2, new GroupingDataflowBlockOptions { BoundedCapacity = 2 });
        var sends = Enumerable.Range(1, 6).Select(i => batch.SendAsync(i)).ToArray();
        var batches = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            batches.Add(string.Join(",", await batch.ReceiveAsync()));
        }
        await Assert.That(string.Join("|", batches)).IsEqualTo("1,2|3,4|5,6");
        foreach (var send in sends)
        {
            await Assert.That(await send).IsTrue();
        }

        var groups = new BatchBlock<int>(1, new GroupingDataflowBlockOptions { MaxNumberOfGroups = 2 });
        await Assert.That(groups.Post(1)).IsTrue();
        await Assert.That(groups.Post(2)).IsTrue();
        await Assert.That(groups.Post(3)).IsFalse();
        await groups.ReceiveAsync();
        await groups.ReceiveAsync();
        await groups.Completion;
    }

    // A non-greedy batch reserves from several sources; an incomplete batch leaves its messages with the source.
    [Test]
    public async Task NonGreedyBatchBlockReleasesReservationsWhenASourceLeaves()
    {
        var batch = new BatchBlock<int>(3, new GroupingDataflowBlockOptions { Greedy = false, BoundedCapacity = 3 });
        var first = new BufferBlock<int>();
        var second = new BufferBlock<int>();
        var third = new BufferBlock<int>();
        first.LinkTo(batch);
        second.LinkTo(batch);
        var thirdLink = third.LinkTo(batch);
        first.Post(1);
        second.Post(2);
        await Task.Delay(20);
        await Assert.That(batch.OutputCount).IsEqualTo(0);

        third.Post(3);
        var full = await batch.ReceiveAsync();
        Array.Sort(full);
        await Assert.That(string.Join(",", full)).IsEqualTo("1,2,3");

        thirdLink.Dispose();
        first.Post(4);
        batch.Complete();
        await batch.Completion;
        await Assert.That(first.Count).IsEqualTo(1);
    }

    // A batch block completes faulted by Fault and canceled by its token.
    [Test]
    public async Task BatchBlockFaultsAndCancels()
    {
        var faulted = new BatchBlock<int>(2);
        faulted.Post(1);
        ((IDataflowBlock)faulted).Fault(new FormatException("batch"));
        var error = await CatchAsync<FormatException>(() => faulted.Completion);
        await Assert.That(error?.Message).IsEqualTo("batch");

        using var cancellation = new CancellationTokenSource();
        var canceled = new BatchBlock<int>(2, new GroupingDataflowBlockOptions { CancellationToken = cancellation.Token });
        canceled.Post(1);
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => canceled.Completion) is not null).IsTrue();
    }

    // A bounded broadcast block postpones sends while a slow target is busy, and a non-greedy join reserves from it.
    [Test]
    public async Task BroadcastBlockPostponesWhenBoundedAndReservesForTargets()
    {
        var broadcast = new BroadcastBlock<int>(x => x * 100, new DataflowBlockOptions { BoundedCapacity = 1 });
        var gate = new TaskCompletionSource();
        var seen = new List<int>();
        var slow = new ActionBlock<int>(
            async x =>
            {
                await gate.Task;
                seen.Add(x);
            },
            new ExecutionDataflowBlockOptions { BoundedCapacity = 1 });
        broadcast.LinkTo(slow, new DataflowLinkOptions { PropagateCompletion = true });

        var sends = Enumerable.Range(1, 4).Select(i => broadcast.SendAsync(i)).ToArray();
        await Task.Delay(20);
        gate.SetResult();
        foreach (var send in sends)
        {
            await Assert.That(await send).IsTrue();
        }
        broadcast.Complete();
        await slow.Completion;

        // A broadcast keeps only its latest value, so the slow target may miss the ones in between.
        await Assert.That(seen.Count >= 1 && seen[0] == 100).IsTrue();

        // A non-greedy join reserves the broadcast's current message before consuming it.
        var source = new BroadcastBlock<int>(x => x);
        var join = new JoinBlock<int, int>(new GroupingDataflowBlockOptions { Greedy = false });
        source.LinkTo(join.Target1);
        var other = new BufferBlock<int>();
        other.LinkTo(join.Target2);
        source.Post(7);
        other.Post(8);
        await Assert.That(await join.ReceiveAsync()).IsEqualTo(Tuple.Create(7, 8));
    }

    // Faulting cloning functions, cancellation and completion without a value for broadcast and write-once blocks.
    [Test]
    public async Task BroadcastAndWriteOnceBlocksFaultAndCancel()
    {
        var broadcast = new BroadcastBlock<int>(x => x == 2 ? throw new FormatException("clone") : x);
        var target = new BufferBlock<int>();
        broadcast.LinkTo(target);
        broadcast.Post(1);
        broadcast.Post(2);
        var error = await CatchAsync<FormatException>(() => broadcast.Completion);
        await Assert.That(error?.Message).IsEqualTo("clone");

        var once = new WriteOnceBlock<int>(x => x == 3 ? throw new FormatException("once") : x);
        once.LinkTo(new BufferBlock<int>());
        once.Post(3);
        await Assert.That((await CatchAsync<FormatException>(() => once.Completion))?.Message).IsEqualTo("once");

        using var cancellation = new CancellationTokenSource();
        var canceledOnce = new WriteOnceBlock<int>(null, new DataflowBlockOptions { CancellationToken = cancellation.Token });
        var canceledBroadcast = new BroadcastBlock<int>(null, new DataflowBlockOptions { CancellationToken = cancellation.Token });
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => canceledOnce.Completion) is not null).IsTrue();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => canceledBroadcast.Completion) is not null).IsTrue();
        await Assert.That(canceledOnce.Post(1)).IsFalse();

        var completedEmpty = new WriteOnceBlock<int>(null);
        completedEmpty.Complete();
        await completedEmpty.Completion;
        await Assert.That(completedEmpty.TryReceive(null, out _)).IsFalse();
        await Assert.That(completedEmpty.ToString()!.StartsWith("WriteOnceBlock")).IsTrue();

        var faultedOnce = new WriteOnceBlock<int>(null);
        ((IDataflowBlock)faultedOnce).Fault(new TimeoutException("fault"));
        await Assert.That((await CatchAsync<TimeoutException>(() => faultedOnce.Completion))?.Message).IsEqualTo("fault");
    }

    // A write-once value goes to every linked target, cloned for each, including one that reserves it.
    [Test]
    public async Task WriteOnceBlockOffersItsValueToEveryLinkedTarget()
    {
        var once = new WriteOnceBlock<int[]>(array => (int[])array.Clone());
        var targets = Enumerable.Range(0, 3).Select(_ => new BufferBlock<int[]>()).ToArray();
        foreach (var target in targets)
        {
            once.LinkTo(target, new DataflowLinkOptions { PropagateCompletion = true });
        }
        var reservingJoin = new JoinBlock<int[], int>(new GroupingDataflowBlockOptions { Greedy = false });
        once.LinkTo(reservingJoin.Target1);
        var right = new BufferBlock<int>();
        right.LinkTo(reservingJoin.Target2);
        right.Post(1);

        once.Post(new[] { 4, 2 });
        foreach (var target in targets)
        {
            await Assert.That(string.Join(",", await target.ReceiveAsync())).IsEqualTo("4,2");
        }
        var joined = await reservingJoin.ReceiveAsync();
        await Assert.That(joined.Item1.Length).IsEqualTo(2);
    }

    // Join blocks end after MaxNumberOfGroups, fault through a target, complete when their targets do, and bound input.
    [Test]
    public async Task JoinBlocksBoundGroupsAndComplete()
    {
        var limited = new JoinBlock<int, int>(new GroupingDataflowBlockOptions { MaxNumberOfGroups = 1 });
        limited.Target1.Post(1);
        limited.Target2.Post(2);
        await Assert.That(await limited.ReceiveAsync()).IsEqualTo(Tuple.Create(1, 2));
        await limited.Completion;
        await Assert.That(limited.Target1.Post(3)).IsFalse();

        var faulted = new JoinBlock<int, int, int>();
        faulted.Target3.Fault(new FormatException("join"));
        await Assert.That((await CatchAsync<FormatException>(() => faulted.Completion))?.Message).IsEqualTo("join");

        var targetsComplete = new JoinBlock<int, int>();
        targetsComplete.Target1.Post(1);
        targetsComplete.Target1.Complete();
        targetsComplete.Target2.Complete();
        await targetsComplete.Completion;
        await Assert.That(targetsComplete.OutputCount).IsEqualTo(0);

        var bounded3 = new JoinBlock<int, int, int>(new GroupingDataflowBlockOptions { BoundedCapacity = 1 });
        var sends = new[] { bounded3.Target1.SendAsync(1), bounded3.Target1.SendAsync(2), bounded3.Target2.SendAsync(3), bounded3.Target2.SendAsync(4), bounded3.Target3.SendAsync(5), bounded3.Target3.SendAsync(6) };
        await Assert.That(await bounded3.ReceiveAsync()).IsEqualTo(Tuple.Create(1, 3, 5));
        await Assert.That(await bounded3.ReceiveAsync()).IsEqualTo(Tuple.Create(2, 4, 6));
        await Task.WhenAll(sends);
    }

    // A bounded greedy join postpones an offer while it is full; if the offering source gives that message to someone
    // else first, the join's attempt to consume it fails and it goes round the loop again (JoinBlock.cs's
    // ConsumeOnePostponedMessage, a loop that returns from inside two locks, the shape of #342).
    [Test]
    public async Task BoundedJoinSkipsAPostponedMessageTakenElsewhere()
    {
        var join = new JoinBlock<int, int>(new GroupingDataflowBlockOptions { BoundedCapacity = 1 });
        var left = new BufferBlock<int>();
        await Assert.That(join.Target1.Post(1)).IsTrue();
        left.LinkTo(join.Target1);
        left.Post(2);
        await Task.Delay(20);

        await Assert.That(left.TryReceive(out var taken)).IsTrue();
        await Assert.That(taken).IsEqualTo(2);
        await Assert.That(join.Target2.Post(10)).IsTrue();
        await Assert.That(await join.ReceiveAsync()).IsEqualTo(Tuple.Create(1, 10));
        // Taking the pair frees room, and the join now tries to consume 2 from left, which no longer has it.
        await Task.Delay(20);

        // The join is full again once left offers 3, so 20 has to wait (SendAsync) rather than be declined (Post).
        left.Post(3);
        var send = join.Target2.SendAsync(20);
        await Assert.That(await join.ReceiveAsync()).IsEqualTo(Tuple.Create(3, 20));
        await Assert.That(await send).IsTrue();
    }

    // Batched join blocks end after MaxNumberOfGroups, flush a partial batch on completion, fault and cancel.
    [Test]
    public async Task BatchedJoinBlocksBoundGroupsAndComplete()
    {
        var join = new BatchedJoinBlock<int, int>(2, new GroupingDataflowBlockOptions { MaxNumberOfGroups = 1 });
        join.Target1.Post(1);
        join.Target2.Post(2);
        var batch = await join.ReceiveAsync();
        await Assert.That(batch.Item1.Count + batch.Item2.Count).IsEqualTo(2);
        await join.Completion;

        var partial = new BatchedJoinBlock<int, int, int>(5);
        partial.Target1.Post(1);
        partial.Target2.Post(2);
        partial.Complete();
        var rest = await partial.ReceiveAsync();
        await Assert.That(rest.Item1.Count + rest.Item2.Count + rest.Item3.Count).IsEqualTo(2);
        await partial.Completion;
        await Assert.That(partial.OutputCount).IsEqualTo(0);
        await Assert.That(partial.BatchSize).IsEqualTo(5);

        var faulted = new BatchedJoinBlock<int, int>(2);
        ((IDataflowBlock)faulted).Fault(new FormatException("batched"));
        await Assert.That((await CatchAsync<FormatException>(() => faulted.Completion))?.Message).IsEqualTo("batched");

        using var cancellation = new CancellationTokenSource();
        var canceled = new BatchedJoinBlock<int, int, int>(2, new GroupingDataflowBlockOptions { CancellationToken = cancellation.Token });
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => canceled.Completion) is not null).IsTrue();
        await Assert.That(Catch<ArgumentOutOfRangeException>(() => new BatchedJoinBlock<int, int>(0)) is not null).IsTrue();
    }

    // SendAsync to a target that postpones: canceled, declined when the target completes, consumed by a non-greedy join.
    [Test]
    public async Task SendAsyncToAPostponingTargetCanBeCanceledOrDeclined()
    {
        var full = new BufferBlock<int>(new DataflowBlockOptions { BoundedCapacity = 1 });
        full.Post(1);
        using var cancellation = new CancellationTokenSource();
        var send = full.SendAsync(2, cancellation.Token);
        await Assert.That(send.IsCompleted).IsFalse();
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => send) is not null).IsTrue();

        var declined = full.SendAsync(3);
        full.Complete();
        await Assert.That(await full.ReceiveAsync()).IsEqualTo(1);
        await Assert.That(await declined).IsFalse();

        var nonGreedy = new JoinBlock<int, int>(new GroupingDataflowBlockOptions { Greedy = false });
        var sentLeft = nonGreedy.Target1.SendAsync(10);
        var sentRight = nonGreedy.Target2.SendAsync(20);
        await Assert.That(await sentLeft).IsTrue();
        await Assert.That(await sentRight).IsTrue();
        await Assert.That(await nonGreedy.ReceiveAsync()).IsEqualTo(Tuple.Create(10, 20));

        var precanceled = new CancellationToken(true);
        await Assert.That(new BufferBlock<int>().SendAsync(1, precanceled).IsCanceled).IsTrue();
    }

    // One observable serves several observers, unsubscribes one, and reports a fault to the rest.
    [Test]
    public async Task ObservablesServeSeveralObserversAndReportErrors()
    {
        var source = new BufferBlock<int>();
        var first = new Recorder();
        var second = new Recorder();
        var observable = source.AsObservable();
        await Assert.That(ReferenceEquals(observable, source.AsObservable())).IsTrue();
        var firstSubscription = observable.Subscribe(first);
        var secondSubscription = observable.Subscribe(second);
        source.Post(1);
        await WaitUntil(() => first.Items.Count == 1 && second.Items.Count == 1);
        secondSubscription.Dispose();
        source.Post(2);
        await WaitUntil(() => first.Items.Count == 2);
        await Assert.That(string.Join(",", second.Items)).IsEqualTo("1");

        ((IDataflowBlock)source).Fault(new FormatException("observed"));
        // Observers get the block's Completion.Exception, the AggregateException.
        var error = await CatchAsync<AggregateException>(() => first.Done.Task);
        await Assert.That(error?.InnerException?.Message).IsEqualTo("observed");
        firstSubscription.Dispose();

        var target = new BufferBlock<int>();
        target.AsObserver().OnError(new TimeoutException("observer"));
        await Assert.That((await CatchAsync<TimeoutException>(() => target.Completion))?.Message).IsEqualTo("observer");
    }

    [Test]
    public async Task ReceiveFromASourceThatOnlyLinks()
    {
        // A source that is not an IReceivableSourceBlock is received from by linking a temporary target to it.
        var inner = new BufferBlock<int>();
        var source = new SourceOnly<int>(inner);
        var first = source.ReceiveAsync(TimeSpan.FromSeconds(5));
        inner.Post(1);
        await Assert.That(await first).IsEqualTo(1);
        inner.Post(2);
        await Assert.That(await source.OutputAvailableAsync()).IsTrue();
        await Assert.That(await source.ReceiveAsync()).IsEqualTo(2);

        using var cancellation = new CancellationTokenSource();
        var pending = source.ReceiveAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => pending) is not null).IsTrue();
        await Assert.That(source.OutputAvailableAsync(cancellation.Token).IsCanceled).IsTrue();

        var timedOut = await CatchAsync<TimeoutException>(() => source.ReceiveAsync(TimeSpan.FromMilliseconds(10)));
        await Assert.That(timedOut is not null).IsTrue();

        inner.Complete();
        await Assert.That(await source.OutputAvailableAsync()).IsFalse();
        await Assert.That(await CatchAsync<InvalidOperationException>(() => source.ReceiveAsync()) is not null).IsTrue();
    }

    // Choose ends canceled when its token is canceled or every source completes, and faults with its action's exception.
    [Test]
    public async Task ChooseSkipsCanceledAndCompletedSources()
    {
        var done = new BufferBlock<int>();
        done.Complete();
        var never = new BufferBlock<string>();
        var result = await CatchAsync<OperationCanceledException>(() => DataflowBlock.Choose(done, _ => { }, never, _ => { }, new DataflowBlockOptions { CancellationToken = new CancellationToken(true) }));
        await Assert.That(result is not null).IsTrue();

        never.Complete();
        var noneLeft = await CatchAsync<OperationCanceledException>(() => DataflowBlock.Choose(done, _ => { }, never, _ => { }));
        await Assert.That(noneLeft is not null).IsTrue();

        var throwing = new BufferBlock<int>();
        throwing.Post(1);
        var fromAction = await CatchAsync<FormatException>(() => DataflowBlock.Choose(throwing, _ => throw new FormatException("branch"), new BufferBlock<int>(), _ => { }));
        await Assert.That(fromAction?.Message).IsEqualTo("branch");
    }

    // A failing block stores the message's text in the exception's Data, as upstream does for diagnostics.
    [Test]
    public async Task ExceptionsCarryTheMessageThatCausedThem()
    {
        var action = new ActionBlock<string>(text => throw new FormatException(text));
        action.Post("payload");
        var error = await CatchAsync<FormatException>(() => action.Completion);
        await Assert.That(error!.Data.Contains("DataflowMessageValue")).IsTrue();
        await Assert.That(error.Data["DataflowMessageValue"]).IsEqualTo("payload");
    }

    // The single-producer core with async work, a bound, and cancellation.
    [Test]
    public async Task SingleProducerActionBlockWithAsyncWorkAndBounds()
    {
        var sum = 0;
        var action = new ActionBlock<int>(
            async x =>
            {
                await Task.Yield();
                sum += x;
            },
            new ExecutionDataflowBlockOptions { SingleProducerConstrained = true, BoundedCapacity = 2 });
        for (var i = 1; i <= 10; i++)
        {
            await Assert.That(await action.SendAsync(i)).IsTrue();
        }
        action.Complete();
        await action.Completion;
        await Assert.That(sum).IsEqualTo(55);

        using var cancellation = new CancellationTokenSource();
        var canceled = new ActionBlock<int>(_ => { }, new ExecutionDataflowBlockOptions { SingleProducerConstrained = true, CancellationToken = cancellation.Token });
        await cancellation.CancelAsync();
        await Assert.That(await CatchAsync<OperationCanceledException>(() => canceled.Completion) is not null).IsTrue();
    }

    // Every block declines offers permanently once completing (NullTarget accepts them still).
    [Test]
    public async Task BlocksDeclineAfterTheyStartCompleting()
    {
        var blocks = new ITargetBlock<int>[]
        {
            new ActionBlock<int>(_ => { }),
            new TransformBlock<int, int>(x => x),
            new TransformManyBlock<int, int>(x => new[] { x }),
            new BufferBlock<int>(),
            new BroadcastBlock<int>(null),
            new WriteOnceBlock<int>(null),
            new BatchBlock<int>(2),
            DataflowBlock.NullTarget<int>(),
        };
        foreach (var block in blocks)
        {
            block.Complete();
            await Assert.That(block.OfferMessage(new DataflowMessageHeader(1), 1, null, false)).IsEqualTo(
                block.GetType().Name.StartsWith("NullTarget") ? DataflowMessageStatus.Accepted : DataflowMessageStatus.DecliningPermanently);
        }
        foreach (var block in blocks.Take(blocks.Length - 1))
        {
            await block.Completion;
        }
    }

    // A Post made while the source's unlinker holds its outgoing lock (here from the target's GetHashCode, which the
    // unlink's registry lookup calls) sees the lock as held: the message is kept and received afterwards. On NetWasm
    // this is the depth count that stands in for Monitor.IsEntered.
    [Test]
    public async Task PostFromInsideAnUnlinkIsKept()
    {
        var source = new BufferBlock<int>();
        var target = new PostsWhileHashed(source);
        var link = source.LinkTo(target);
        target.Armed = true;
        link.Dispose();
        await Assert.That(target.Posted).IsTrue();
        await Assert.That(await source.ReceiveAsync()).IsEqualTo(2);
        await Assert.That(target.Offers).IsEqualTo(0);
    }

    private static string Sorted(List<int> items)
    {
        items.Sort();
        return string.Join(",", items);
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

    // A target that, once armed, posts 2 to its source the first time its hash code is asked for, and declines offers.
    private sealed class PostsWhileHashed : ITargetBlock<int>
    {
        private readonly BufferBlock<int> _source;
        public PostsWhileHashed(BufferBlock<int> source) => _source = source;
        public bool Armed { get; set; }
        public bool Posted { get; private set; }
        public int Offers { get; private set; }
        public Task Completion { get; } = new TaskCompletionSource().Task;
        public void Complete() { }
        public void Fault(Exception exception) { }
        public DataflowMessageStatus OfferMessage(DataflowMessageHeader messageHeader, int messageValue, ISourceBlock<int>? source, bool consumeToAccept)
        {
            Offers++;
            return DataflowMessageStatus.Declined;
        }

        public override int GetHashCode()
        {
            if (Armed && !Posted)
            {
                Posted = true;
                _source.Post(2);
            }
            return 1;
        }

        public override bool Equals(object? obj) => ReferenceEquals(this, obj);
    }

    // Exposes only ISourceBlock<T>, so the receive helpers cannot take the TryReceive fast path.
    private sealed class SourceOnly<T> : ISourceBlock<T>
    {
        private readonly ISourceBlock<T> _inner;
        public SourceOnly(ISourceBlock<T> inner) => _inner = inner;
        public Task Completion => _inner.Completion;
        public void Complete() => _inner.Complete();
        public void Fault(Exception exception) => _inner.Fault(exception);
        public IDisposable LinkTo(ITargetBlock<T> target, DataflowLinkOptions linkOptions) => _inner.LinkTo(target, linkOptions);
        public T? ConsumeMessage(DataflowMessageHeader messageHeader, ITargetBlock<T> target, out bool messageConsumed) =>
            _inner.ConsumeMessage(messageHeader, target, out messageConsumed);
        public bool ReserveMessage(DataflowMessageHeader messageHeader, ITargetBlock<T> target) => _inner.ReserveMessage(messageHeader, target);
        public void ReleaseReservation(DataflowMessageHeader messageHeader, ITargetBlock<T> target) => _inner.ReleaseReservation(messageHeader, target);
    }
}
