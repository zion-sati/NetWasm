// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from System.Private.CoreLib TaskScheduler for a single managed reactor.

using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace System.Threading.Tasks;

public abstract class TaskScheduler
{
    private static int s_nextId;
    private int _id;
    private readonly bool _isDefaultScheduler;

    protected TaskScheduler() { }

    private TaskScheduler(bool isDefaultScheduler) =>
        _isDefaultScheduler = isDefaultScheduler;

    public static TaskScheduler Default => DefaultScheduler.Instance;
    public static TaskScheduler Current => Task.InternalCurrentScheduler ?? Default;
    public virtual int MaximumConcurrencyLevel => int.MaxValue;
    internal bool IsDefaultScheduler => _isDefaultScheduler;

    public int Id
    {
        get
        {
            if (_id == 0)
            {
                do { _id = unchecked(++s_nextId); } while (_id == 0);
            }
            return _id;
        }
    }

    private static EventHandler<UnobservedTaskExceptionEventArgs>? s_unobservedTaskException;

    // Installed by the first subscription, so an application that never
    // subscribes brings no event arguments or AggregateException into its
    // task finalizers (issue #128).
    internal static Action<TaskExceptionTracker>? UnobservedPublisher { get; private set; }

    public static event EventHandler<UnobservedTaskExceptionEventArgs>? UnobservedTaskException
    {
        add
        {
            UnobservedPublisher = TaskExceptionTracker.Publish;
            s_unobservedTaskException += value;
        }
        remove => s_unobservedTaskException -= value;
    }

    public static TaskScheduler FromCurrentSynchronizationContext() => new SynchronizationContextTaskScheduler();

    protected internal abstract void QueueTask(Task task);
    protected abstract bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued);
    protected abstract IEnumerable<Task>? GetScheduledTasks();
    protected internal virtual bool TryDequeue(Task task) => false;

    protected bool TryExecuteTask(Task task)
    {
        if (task.ExecutingTaskScheduler != this)
            throw new InvalidOperationException("The task is associated with a different scheduler.");
        return task.ExecuteEntry();
    }

    internal bool TryRunInline(Task task, bool previouslyQueued)
    {
        if (task.ExecutingTaskScheduler is null || task.HasEnteredExecution || task.IsCompleted)
            return false;
        if (task.ExecutingTaskScheduler != this)
            return task.ExecutingTaskScheduler.TryRunInline(task, previouslyQueued);
        var inlined = TryExecuteTaskInline(task, previouslyQueued);
        if (inlined && !task.HasEnteredExecution && !task.IsCanceled)
            throw new InvalidOperationException("The scheduler reported inline execution without executing the task.");
        return inlined;
    }

    internal static void PublishUnobservedTaskException(Task sender, UnobservedTaskExceptionEventArgs args) =>
        s_unobservedTaskException?.Invoke(sender, args);

    // Event-only consumers must not retain a platform scheduler or its queue.
    private static class DefaultScheduler
    {
        internal static readonly TaskScheduler Instance = new ReactorTaskScheduler();
    }

    private sealed class ReactorTaskScheduler : TaskScheduler
    {
        internal ReactorTaskScheduler()
            : base(isDefaultScheduler: true)
        {
        }

        // Queued tasks, oldest first, in a ring whose length is a power of two. The host loop holds at most one
        // posted drain, never a task: a task that a wait runs inline is taken back off this queue, as upstream's
        // ThreadPoolTaskScheduler pops it from the work queue, so code that waits on Task.Run without yielding to
        // the loop keeps neither the finished task nor a loop entry alive.
        private Task?[] _queue = [];
        private int _head;
        private int _count;
        private bool _drainPosted;
        private Action? _drain;

        public override int MaximumConcurrencyLevel => 1;

        protected internal override void QueueTask(Task task)
        {
            var loop = PlatformServices.Scheduler;
            if (loop is UnpumpedScheduler)
            {
                // Nothing pumps the loop, so queued work never runs; the task is not kept either.
                return;
            }

            if (_count == _queue.Length)
            {
                Grow();
            }

            _queue[(_head + _count) & (_queue.Length - 1)] = task;
            _count++;
            PostDrain(loop);
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            if (taskWasPreviouslyQueued)
            {
                // A wait usually inlines the task queued last (Task.Run(...).Result) or first (waiting in order).
                // One queued elsewhere stays queued, and its drain finds it has already run.
                _ = TryRemoveLast(task) || TryRemoveFirst(task);
            }

            return TryExecuteTask(task);
        }

        protected override IEnumerable<Task>? GetScheduledTasks() =>
            throw new NotSupportedException("The host scheduler does not expose its pending task queue.");

        // Runs the oldest task, one per loop turn, so other ready work still interleaves with tasks. The next drain
        // is posted before the task runs, so the queue keeps moving whatever the task does.
        private void Drain()
        {
            _drainPosted = false;
            if (_count == 0)
            {
                return;
            }

            var task = _queue[_head]!;
            _queue[_head] = null;
            _head = (_head + 1) & (_queue.Length - 1);
            _count--;
            if (_count != 0)
            {
                PostDrain(PlatformServices.Scheduler);
            }

            TryExecuteTask(task);
        }

        private void PostDrain(IPlatformScheduler loop)
        {
            if (!_drainPosted)
            {
                _drainPosted = true;
                loop.Post(_drain ??= Drain);
            }
        }

        private bool TryRemoveLast(Task task)
        {
            if (_count == 0)
            {
                return false;
            }

            var last = (_head + _count - 1) & (_queue.Length - 1);
            if (_queue[last] != task)
            {
                return false;
            }

            _queue[last] = null;
            _count--;
            return true;
        }

        private bool TryRemoveFirst(Task task)
        {
            if (_count == 0 || _queue[_head] != task)
            {
                return false;
            }

            _queue[_head] = null;
            _head = (_head + 1) & (_queue.Length - 1);
            _count--;
            return true;
        }

        private void Grow()
        {
            var grown = new Task?[_queue.Length == 0 ? 4 : _queue.Length * 2];
            for (var i = 0; i < _count; i++)
            {
                grown[i] = _queue[(_head + i) & (_queue.Length - 1)];
            }

            _queue = grown;
            _head = 0;
        }
    }

    private sealed class SynchronizationContextTaskScheduler : TaskScheduler
    {
        private readonly SynchronizationContext _context = SynchronizationContext.Current ??
            throw new InvalidOperationException("There is no current SynchronizationContext.");

        public override int MaximumConcurrencyLevel => 1;

        protected internal override void QueueTask(Task task) =>
            _context.Post(static state => ((Task)state!).ExecuteEntry(), task);

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) =>
            SynchronizationContext.Current == _context && TryExecuteTask(task);

        protected override IEnumerable<Task>? GetScheduledTasks() => null;
    }
}
