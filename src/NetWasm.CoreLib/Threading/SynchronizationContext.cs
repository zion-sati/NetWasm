// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Portions adapted from dotnet/runtime System.Private.CoreLib at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Adapted, not ported: upstream's base Post queues the callback to the thread pool and Send runs it on the calling
// thread. NetWasm has no thread pool and one managed reactor, so Post schedules the callback on that reactor's queue
// (PostedCallback) and Send runs it in place; the public contract is upstream's.

using System.Runtime.InteropServices;

namespace System.Threading
{
    public delegate void SendOrPostCallback(object? state);

    /// <summary>Provides a single-thread callback dispatch boundary.</summary>
    public class SynchronizationContext
    {
        private static SynchronizationContext? s_current;
        private bool _requireWaitNotification;

        public SynchronizationContext()
        {
        }

        public static SynchronizationContext? Current => s_current;

        protected void SetWaitNotificationRequired() => _requireWaitNotification = true;

        public bool IsWaitNotificationRequired() => _requireWaitNotification;

        public virtual void Send(SendOrPostCallback callback, object? state)
        {
            if (callback == null)
            {
                throw new ArgumentNullException();
            }

            callback(state);
        }

        public virtual void Post(SendOrPostCallback callback, object? state)
        {
            if (callback == null)
            {
                throw new ArgumentNullException();
            }

            new PostedCallback(callback, state).Schedule();
        }

        public virtual void OperationStarted()
        {
        }

        public virtual void OperationCompleted()
        {
        }

        [CLSCompliant(false)]
        public virtual int Wait(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout) =>
            WaitHelper(waitHandles, waitAll, millisecondsTimeout);

        [CLSCompliant(false)]
        protected static int WaitHelper(IntPtr[] waitHandles, bool waitAll, int millisecondsTimeout)
        {
            ArgumentNullException.ThrowIfNull(waitHandles);

            return WaitHandle.WaitMultipleIgnoringSyncContext(waitHandles, waitAll, millisecondsTimeout);
        }

        public static void SetSynchronizationContext(SynchronizationContext? context)
        {
            AmbientContextChanges.Made = true;
            s_current = context;
        }

        // Puts back a context the runtime saved, which is no change the program makes (AmbientContextChanges).
        internal static void RestoreCurrent(SynchronizationContext? context) => s_current = context;

        public virtual SynchronizationContext CreateCopy() => new();

        private sealed class PostedCallback
        {
            private readonly SendOrPostCallback _callback;
            private readonly object? _state;
            private readonly ExecutionContext? _executionContext;
            private IPlatformSchedule? _schedule;

            internal PostedCallback(SendOrPostCallback callback, object? state)
            {
                _callback = callback;
                _state = state;
                _executionContext = ExecutionContext.Capture();
            }

            internal void Schedule() =>
                _schedule = PlatformServices.Scheduler.Post(Run);

            private void Run()
            {
                _schedule?.Cancel();
                _schedule = null;
                if (_executionContext is null)
                {
                    _callback(_state);
                    return;
                }

                ExecutionContext.Run(
                    _executionContext,
                    static state => ((PostedCallback)state!).Invoke(),
                    this);
            }

            private void Invoke() => _callback(_state);
        }
    }
}
