// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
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
/// </remarks>
public sealed class LargeStackWorkRunner : ILargeStackWorkRunner
{
    public const int StackSize = 256 * 1024 * 1024;

    // About as long as the thread pool's workers spin for work before they sleep.
    private const int SpinLimit = 50;
    // As many threads as processors, and two on one processor, so a caller and one item can run side by side.
    private static readonly int MaximumThreads = Math.Max(2, Environment.ProcessorCount);
    // An object, not a Lock: waiting threads use Monitor.Wait and Monitor.Pulse on it.
    private readonly object _gate = new();
    private readonly Queue<WorkItem> _pending = new();
    // Guarded by the gate: threads started, threads waiting for work, and queued work no thread has taken.
    private int _threads;
    private int _waiting;
    private int _queued;

    /// <summary>The process's own threads, which every compilation in it shares.</summary>
    public static LargeStackWorkRunner Shared { get; } = new();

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
        for (var helper = participates ? 1 : 0; helper < count; helper++)
        {
            Enqueue(items.RunEach);
        }

        if (participates)
        {
            items.RunEach();
        }

        items.Wait();
    }

    // A queued item goes to a waiting thread, or to a new one while queued work outnumbers the waiting threads and
    // fewer than the maximum have started; otherwise it waits for a thread to finish what it runs.
    private void Enqueue(Action body)
    {
        var item = new WorkItem(ExecutionContext.Capture(), body);
        bool start;
        lock (_gate)
        {
            _pending.Enqueue(item);
            _queued++;
            start = _queued > _waiting && _threads < MaximumThreads;
            if (start)
            {
                _threads++;
            }
            else
            {
                Monitor.Pulse(_gate);
            }
        }

        if (start)
        {
            // Unsafe: without the execution context of the call that starts it. Started with it, the thread would
            // keep it, and the compilation it belongs to, for as long as the process runs, and hand it to work
            // whose caller suppressed flow.
            new Thread(Work, StackSize)
            {
                IsBackground = true,
                Name = "NetWasm compiler worker",
            }.UnsafeStart();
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
            var item = Next();
            ExecutionContext.Run(item.Context ?? empty, static state => ((Action)state!)(), item.Body);
        }
    }

    // The next queued item, waiting for one.
    private WorkItem Next()
    {
        lock (_gate)
        {
            if (_pending.Count != 0)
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
            while (_pending.Count == 0)
            {
                Monitor.Wait(_gate);
            }

            _waiting--;
            return Take();
        }
    }

    // Under the gate.
    private WorkItem Take()
    {
        _queued--;
        return _pending.Dequeue();
    }

    private readonly record struct WorkItem(ExecutionContext? Context, Action Body);

    // One Run's items: each runner takes the next index until none is left, so a helper that starts late finds
    // nothing and returns, touching only the index, never the disposed countdown.
    private sealed class IndexedItems(int count, Action<int> body) : IDisposable
    {
        private readonly ExceptionDispatchInfo?[] _failures = new ExceptionDispatchInfo?[count];
        private readonly CountdownEvent _finished = new(count);
        private int _next = -1;

        internal void RunEach()
        {
            for (var index = Interlocked.Increment(ref _next); index < count; index = Interlocked.Increment(ref _next))
            {
                try
                {
                    body(index);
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
