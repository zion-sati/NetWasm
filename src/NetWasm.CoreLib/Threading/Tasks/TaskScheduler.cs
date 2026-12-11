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

        // Queued tasks, oldest first. The host loop holds at most one posted drain, never a task. A wait that runs a
        // queued task inline takes it back off the queue when it is the task queued last (Task.Run(...).Result) or
        // first (waiting on tasks in order), as upstream's ThreadPoolTaskScheduler pops it from the work queue, so
        // code that waits on Task.Run without yielding to the loop keeps neither the finished task nor a loop entry
        // alive. A task queued between others stays queued, and its drain finds it has already run.
        private readonly RingQueue<Task> _queue = new();
        private bool _drainPosted;
        private Action? _drain;

        public override int MaximumConcurrencyLevel => 1;

        protected internal override void QueueTask(Task task)
        {
            if (!PlatformServices.SchedulerRunsPostedWork)
            {
                // Nothing pumps the loop, so queued work never runs; the task is not kept either.
                return;
            }

            _queue.Enqueue(task);
            PostDrain();
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            if (taskWasPreviouslyQueued)
            {
                _ = _queue.TryRemoveLast(task) || _queue.TryRemoveFirst(task);
            }

            return TryExecuteTask(task);
        }

        protected override IEnumerable<Task>? GetScheduledTasks() =>
            throw new NotSupportedException("The host scheduler does not expose its pending task queue.");

        // Runs the oldest task. The next drain is posted first, behind the loop's other ready work, so the queue
        // keeps moving whatever the task does and other work still runs between tasks.
        private void Drain()
        {
            _drainPosted = false;
            if (!_queue.TryDequeue(out var task))
            {
                return;
            }

            if (_queue.Count != 0)
            {
                PostDrain();
            }

            TryExecuteTask(task);
        }

        private void PostDrain()
        {
            if (!_drainPosted)
            {
                _drainPosted = true;
                PlatformServices.Scheduler.Post(_drain ??= Drain);
            }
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
