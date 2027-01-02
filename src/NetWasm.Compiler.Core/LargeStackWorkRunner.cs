// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace NetWasm.Compiler.Core;

/// <summary>
/// Runs compiler work on threads whose stack holds code nested as deep as real programs nest it.
/// </summary>
/// <remarks>
/// Passes over a method recurse once per nesting level: structuring a 3,000-arm <c>if</c>/<c>else if</c> chain
/// recurses 3,000 levels, about 1.4 KB each. A thread pool thread has about 1.5 MB of stack, and a Windows main
/// thread 1 MB, so such a method crashed the compiler. These threads reserve 256 MB, about 190,000 levels; the
/// stack is reserved address space, committed only as deep as a thread goes. Idle threads are reused, as the
/// thread pool reuses its own, and there are at most as many as processors: compilations running side by side,
/// as a test host runs them, share them, so their working sets do not all grow at once. A large-stack thread that
/// runs work takes its own items too, so it never waits for a thread, only for items other threads are running;
/// items therefore must not wait for each other. An idle thread blocks without running until there is work again.
/// The threads live as long as the process, so neither they nor their queue keep anything of a call that has
/// returned: its places no thread took leave the queue, and an idle thread's frames hold no work.
/// </remarks>
public sealed class LargeStackWorkRunner(ILargeStackThreadStarter threadStarter) : ILargeStackWorkRunner
{
    // About as long as the thread pool's workers spin for work before they sleep.
    private const int SpinLimit = 50;
    // As many threads as processors, and two on one processor, so a caller and one item can run side by side.
    private static readonly int MaximumThreads = Math.Max(2, Environment.ProcessorCount);
    // An object, not a Lock: waiting threads use Monitor.Wait and Monitor.Pulse on it.
    private readonly object _gate = new();
    private readonly LinkedList<Request> _requests = new();
    private readonly ILargeStackThreadStarter _threadStarter = threadStarter ?? throw new ArgumentNullException(nameof(threadStarter));
    // Guarded by the gate: threads started, threads waiting for work, and places of requests no thread has taken.
    private int _threads;
    private int _waiting;
    private int _queued;

    [ThreadStatic]
    private static bool t_largeStack;

    /// <summary>Whether the current thread is a runner's.</summary>
    public static bool IsCurrentThread => t_largeStack;

    public void Run(int count, Action<int> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0)
        {
            return;
        }

        using var items = new IndexedItems(count, body);
        var participates = t_largeStack;
        var request = Ask(items, participates ? count - 1 : count);
        try
        {
            if (participates)
            {
                items.RunEach();
            }

            items.Wait();
        }
        finally
        {
            Withdraw(request);
        }
    }

    // Asks for as many threads as there are places. Each place goes to a waiting thread, or to a new one while open
    // places outnumber the waiting threads and fewer than the maximum have started; otherwise it waits for a thread
    // to finish what it runs.
    private LinkedListNode<Request>? Ask(IndexedItems items, int places)
    {
        if (places == 0)
        {
            return null;
        }

        var request = new LinkedListNode<Request>(new Request(ExecutionContext.Capture(), items, places));
        int starting;
        lock (_gate)
        {
            _requests.AddLast(request);
            _queued += places;
            starting = Math.Clamp(_queued - _waiting, 0, Math.Min(places, MaximumThreads - _threads));
            _threads += starting;
            for (var place = starting; place < places; place++)
            {
                Monitor.Pulse(_gate);
            }
        }

        for (; starting > 0; starting--)
        {
            try
            {
                _threadStarter.Start(Work);
            }
            catch (Exception failure) when (failure is OutOfMemoryException or ThreadStartException)
            {
                GoOnWithout(starting, failure);
                break;
            }
        }

        return request;
    }

    // The system has no room for these threads, which reserve much address space: the ones there are run the work. With
    // none, nothing would ever run it, so every call that waits fails, also one that counted on these threads.
    private void GoOnWithout(int threads, Exception failure)
    {
        Request[] abandoned;
        lock (_gate)
        {
            _threads -= threads;
            if (_threads != 0)
            {
                Monitor.PulseAll(_gate);
                return;
            }

            abandoned = [.. _requests];
            _requests.Clear();
            _queued = 0;
        }

        foreach (var request in abandoned) request.Items.Fail(failure);
    }

    // The call returns, so the places no thread has taken have nothing left to run.
    private void Withdraw(LinkedListNode<Request>? request)
    {
        if (request is null)
        {
            return;
        }

        lock (_gate)
        {
            if (request.List is null)
            {
                return;
            }

            _requests.Remove(request);
            _queued -= request.Value.Places;
        }
    }

    private void Work()
    {
        t_largeStack = true;
        // The thread started without a context, so this is the empty one. Work whose caller suppressed flow runs in
        // it, and what the work sets there ends with the work, as the thread pool resets its own threads.
        var empty = ExecutionContext.Capture()!;
        while (true)
        {
            RunNext(empty);
        }
    }

    // A frame of its own for each piece of work: in the frame of the endless loop above, the last request would stay
    // referenced for as long as the thread waits for another.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void RunNext(ExecutionContext empty)
    {
        var request = Next();
        ExecutionContext.Run(request.Context ?? empty, static state => ((IndexedItems)state!).RunEach(), request.Items);
    }

    // The first request with an open place, waiting for one.
    private Request Next()
    {
        lock (_gate)
        {
            if (_requests.Count != 0)
            {
                return Take();
            }

            // Waiting from here until it takes work or ends, spinning included: a producer counts on it.
            _waiting++;
        }

        // Work arrives in quick succession, as the thread pool's own workers find, so the thread watches for it
        // briefly before it sleeps and needs no wake-up for most of it.
        var spinner = default(SpinWait);
        for (var spin = 0; spin < SpinLimit && Volatile.Read(ref _queued) == 0; spin++)
        {
            spinner.SpinOnce(sleep1Threshold: -1);
        }

        lock (_gate)
        {
            while (_requests.Count == 0)
            {
                Monitor.Wait(_gate);
            }

            _waiting--;
            return Take();
        }
    }

    // Under the gate: takes a place of the first request, which leaves the queue with its last one.
    private Request Take()
    {
        var request = _requests.First!.Value;
        _queued--;
        if (--request.Places == 0)
        {
            _requests.RemoveFirst();
        }

        return request;
    }

    // What one call asks of the threads: its items, in its execution context, once for each place. The gate guards Places,
    // the places no thread has taken.
    private sealed class Request(ExecutionContext? context, IndexedItems items, int places)
    {
        internal ExecutionContext? Context { get; } = context;

        internal IndexedItems Items { get; } = items;

        internal int Places { get; set; } = places;
    }

    // One Run's items: each runner takes the next index until none is left, so a helper that starts late finds
    // nothing and returns, touching only the index, never the disposed countdown.
    private sealed class IndexedItems(int count, Action<int> body) : IDisposable
    {
        private readonly ExceptionDispatchInfo?[] _failures = new ExceptionDispatchInfo?[count];
        private readonly CountdownEvent _finished = new(count);
        private int _next = -1;

        internal void RunEach() => Finish(body);

        // The items no thread has taken fail, for want of a thread to run them.
        internal void Fail(Exception failure) => Finish(_ => ExceptionDispatchInfo.Throw(failure));

        private void Finish(Action<int> action)
        {
            for (var index = Interlocked.Increment(ref _next); index < count; index = Interlocked.Increment(ref _next))
            {
                try
                {
                    action(index);
                }
#pragma warning disable CA1031 // Rethrown by Wait, on the calling thread.
                catch (Exception exception)
#pragma warning restore CA1031
                {
                    _failures[index] = ExceptionDispatchInfo.Capture(exception);
                }
                finally
                {
                    _finished.Signal();
                }
            }
        }

        internal void Wait()
        {
            _finished.Wait();
            foreach (var failure in _failures) failure?.Throw();
        }

        public void Dispose() => _finished.Dispose();
    }
}
