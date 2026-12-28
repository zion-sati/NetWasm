// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

public sealed class LargeStackWorkRunnerTests
{
    // About 64 MB of frames: far past a thread pool thread's 1.5 MB, well inside the 256 MB reserved.
    private const int Depth = 64 * 1024;

    [Fact]
    public void EveryIndexRunsOnALargeStackThreadWithRoomForDeepRecursion()
    {
        var ran = new ConcurrentDictionary<int, bool>();

        LargeStackWorkRunnerFactory.Shared.Run(3, index =>
        {
            ran[index] = LargeStackWorkRunner.IsCurrentThread;
            Assert.Equal(Depth, Recurse(Depth));
        });

        Assert.Equal([0, 1, 2], ran.Keys.Order());
        Assert.All(ran.Values, Assert.True);
        Assert.False(LargeStackWorkRunner.IsCurrentThread);
    }

    // Compilations side by side, as a test host runs them, share the threads: there are never more than processors
    // (two on one processor), however much work is queued.
    [Fact]
    public void ThreadsNeverOutnumberTheProcessors()
    {
        var threads = new ConcurrentDictionary<int, bool>();
        var maximum = Math.Max(2, Environment.ProcessorCount);

        LargeStackWorkRunnerFactory.Shared.Run(4 * maximum, _ =>
        {
            threads[Environment.CurrentManagedThreadId] = true;
            Thread.Sleep(10);
        });

        Assert.InRange(threads.Count, 1, maximum);
    }

    // A large-stack thread runs its own items, so it never waits for a thread, only for items other threads run.
    [Fact]
    public void ALargeStackCallerRunsItsOwnItems()
    {
        var (caller, item) = Call(() =>
        {
            var ranOn = 0;
            LargeStackWorkRunnerFactory.Shared.Run(1, _ => ranOn = Environment.CurrentManagedThreadId);
            return (Environment.CurrentManagedThreadId, ranOn);
        });

        Assert.Equal(caller, item);
    }

    [Fact]
    public void ACallReturnsItsResultFromALargeStackThread()
    {
        var caller = Environment.CurrentManagedThreadId;

        var (thread, depth) = Call(() => (Environment.CurrentManagedThreadId, Recurse(Depth)));

        Assert.NotEqual(caller, thread);
        Assert.Equal(Depth, depth);
        // A call from a large-stack thread stays on it.
        var (outer, inner) = Call(() =>
            (Environment.CurrentManagedThreadId, Call(() => Environment.CurrentManagedThreadId)));
        Assert.Equal(outer, inner);
    }

    // Work runs in the caller's execution context, and without one when the caller suppressed its flow.
    [Fact]
    public void WorkRunsInTheCallersExecutionContextUnlessItsFlowIsSuppressed()
    {
        var context = new AsyncLocal<string?> { Value = "compilation" };
        string? flowed = null;
        string? suppressed = "unset";

        LargeStackWorkRunnerFactory.Shared.Run(1, _ => flowed = context.Value);
        using (ExecutionContext.SuppressFlow())
        {
            LargeStackWorkRunnerFactory.Shared.Run(1, _ => suppressed = context.Value);
        }

        Assert.Equal("compilation", flowed);
        Assert.Null(suppressed);
    }

    // A thread keeps nothing of the context of the call that started it: work whose caller suppressed flow, run on
    // it later, sees no context. Here one call, with a value in its context, starts every thread.
    [Fact]
    public void AThreadKeepsNoContextOfTheCallThatStartedIt()
    {
        var run = new LargeStackWorkRunner(new LargeStackThreadStarter()).Run;
        var context = new AsyncLocal<string?> { Value = "compilation" };
        string? suppressed = "unset";

        RunOnEveryThread(run, _ => { });
        using (ExecutionContext.SuppressFlow())
        {
            run(1, _ => suppressed = context.Value);
        }

        Assert.Null(suppressed);
    }

    // What work whose caller suppressed flow sets in its context ends with the work: the next such work on the same
    // thread sees none of it.
    [Fact]
    public void WhatWorkWithoutAContextSetsEndsWithTheWork()
    {
        var run = new LargeStackWorkRunner(new LargeStackThreadStarter()).Run;
        var context = new AsyncLocal<string?>();
        var seen = new ConcurrentBag<string?>();

        using (ExecutionContext.SuppressFlow())
        {
            RunOnEveryThread(run, _ => context.Value = "left behind");
            RunOnEveryThread(run, _ => seen.Add(context.Value));
        }

        Assert.Equal(Threads, seen.Count);
        Assert.All(seen, Assert.Null);
    }

    // A call that has returned leaves nothing behind, though every thread was busy and took none of its places: they
    // would hold what the call worked on for as long as other work keeps the threads busy.
    [Fact]
    public void AReturnedCallLeavesNothingWhileTheThreadsAreBusy()
    {
        var run = new LargeStackWorkRunner(new LargeStackThreadStarter()).Run;
        using var allRunning = new Barrier(Threads);
        using var checkedAll = new ManualResetEventSlim();
        var kept = true;

        run(Threads, index =>
        {
            Assert.True(allRunning.SignalAndWait(TimeSpan.FromMinutes(10)));
            if (index != 0)
            {
                Assert.True(checkedAll.Wait(TimeSpan.FromMinutes(10)));
                return;
            }

            kept = IsKept(RunOn(run, Threads));
            checkedAll.Set();
        });

        Assert.False(kept);
    }

    // Nor does a thread that waits for work hold the last work it ran.
    [Fact]
    public void AnIdleThreadHoldsNothingOfTheWorkItRan()
    {
        var run = new LargeStackWorkRunner(new LargeStackThreadStarter()).Run;

        Assert.False(IsKept(RunOn(run, Threads)));
    }

    // Each thread reserves 256 MB of address space, which a process under a limit may not have left.
    [Theory]
    [InlineData(typeof(OutOfMemoryException))]
    [InlineData(typeof(ThreadStartException))]
    public void ACallFailsWhenNoThreadCanStartAndTheNextOneTriesAgain(Type failure)
    {
        var starter = new LimitedThreadStarter(0, failure);
        var run = new LargeStackWorkRunner(starter).Run;

        var thrown = Record.Exception(() => run(3, _ => Assert.Fail("no thread to run on")));

        Assert.IsType(failure, thrown);
        starter.Limit = 1;
        Assert.Equal([0, 1, 2], Ran(run, 3));
    }

    [Fact]
    public void TheThreadsThatStartedRunTheWorkOfTheOnesThatCouldNot()
    {
        var starter = new LimitedThreadStarter(1, typeof(OutOfMemoryException));
        var run = new LargeStackWorkRunner(starter).Run;

        Assert.Equal([0, 1, 2, 3], Ran(run, 4));
        Assert.Equal([0, 1, 2, 3], Ran(run, 4));
        Assert.Equal(1, starter.Started);
    }

    // The second call asks for no thread, since the first has asked for all there may be. None of them starts.
    [Fact]
    public async Task ACallThatCountedOnAnothersThreadsFailsWithIt()
    {
        var token = TestContext.Current.CancellationToken;
        using var starting = new ManualResetEventSlim();
        using var fail = new ManualResetEventSlim();
        var starter = new LimitedThreadStarter(0, typeof(OutOfMemoryException))
        {
            BeforeFailure = () =>
            {
                starting.Set();
                Assert.True(fail.Wait(TimeSpan.FromMinutes(10), token));
            },
        };
        var runner = new LargeStackWorkRunner(starter);

        var first = Task.Run(() => runner.Run(Threads, _ => { }), token);
        Assert.True(starting.Wait(TimeSpan.FromMinutes(10), token));
        var second = Task.Run(() => runner.Run(1, _ => { }), token);
        SpinWait.SpinUntil(() => second.Status == TaskStatus.Running, TimeSpan.FromMinutes(1));
        await Task.Delay(200, token);
        fail.Set();

        await Assert.ThrowsAsync<OutOfMemoryException>(() => first.WaitAsync(TimeSpan.FromMinutes(10), token));
        await Assert.ThrowsAsync<OutOfMemoryException>(() => second.WaitAsync(TimeSpan.FromMinutes(10), token));
    }

    private static int[] Ran(Action<int, Action<int>> run, int count)
    {
        var ran = new ConcurrentBag<int>();
        run(count, ran.Add);
        return [.. ran.Order()];
    }

    private sealed class LimitedThreadStarter(int limit, Type failure) : ILargeStackThreadStarter
    {
        private readonly LargeStackThreadStarter _starter = new();

        public int Limit { get; set; } = limit;

        public int Started { get; private set; }

        public Action BeforeFailure { get; init; } = static () => { };

        public void Start(Action work)
        {
            if (Started == Limit)
            {
                BeforeFailure();
                throw (Exception)Activator.CreateInstance(failure, nonPublic: true)!;
            }

            Started++;
            _starter.Start(work);
        }
    }

    [Fact]
    public void ARunnerNeedsAThreadStarter() =>
        Assert.Equal("threadStarter", Assert.Throws<ArgumentNullException>(() => new LargeStackWorkRunner(null!)).ParamName);

    // Its own frame, so that the test holds none of the work itself.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RunOn(Action<int, Action<int>> run, int count)
    {
        var work = new object();
        run(count, _ => GC.KeepAlive(work));
        return new WeakReference(work);
    }

    // A thread may still be on its way back from the work, so the check gives it time.
    private static bool IsKept(WeakReference work)
    {
        for (var attempt = 0; attempt < 100 && work.IsAlive; attempt++)
        {
            GC.Collect();
            Thread.Sleep(10);
        }

        return work.IsAlive;
    }

    private static readonly int Threads = Math.Max(2, Environment.ProcessorCount);

    // One item on each thread: the items wait until all of them run, so each holds its own thread, and on threads
    // that do not exist yet the call starts every one.
    private static void RunOnEveryThread(Action<int, Action<int>> run, Action<int> body)
    {
        using var allRunning = new Barrier(Threads);
        run(Threads, index =>
        {
            body(index);
            Assert.True(allRunning.SignalAndWait(TimeSpan.FromMinutes(10)));
        });
    }

    [Fact]
    public void FailuresAreRethrownOnTheCallingThreadLowestIndexFirst()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => LargeStackWorkRunnerFactory.Shared.Run(3, index =>
        {
            if (index > 0) throw new InvalidOperationException($"failed {index}");
        }));
        Assert.Equal("failed 1", failure.Message);
        Assert.Equal("call failed", Assert.Throws<InvalidOperationException>(() =>
            Call<int>(() => throw new InvalidOperationException("call failed"))).Message);
    }

    [Fact]
    public void NoWorkStartsNoThreadAndBadArgumentsAreRejected()
    {
        LargeStackWorkRunnerFactory.Shared.Run(0, _ => Assert.Fail("nothing to run"));
        Assert.Throws<ArgumentNullException>(() => LargeStackWorkRunnerFactory.Shared.Run(1, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => LargeStackWorkRunnerFactory.Shared.Run(-1, _ => { }));
    }

    private static TResult Call<TResult>(Func<TResult> work)
    {
        TResult result = default!;
        LargeStackWorkRunnerFactory.Shared.Run(1, _ => result = work());
        return result;
    }

    // Each frame holds a 1 KB buffer the next call reads, so no frame can be optimized away.
    private static int Recurse(int remaining)
    {
        Span<byte> frame = stackalloc byte[1024];
        frame[remaining % frame.Length] = 1;
        return remaining == 0 ? 0 : 1 + Recurse(remaining - 1) + frame[remaining % frame.Length] - 1;
    }
}
