// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System.Threading.Tasks;

// The synchronous half of an async-over-sync base method, such as TextWriter.WriteAsync or Stream.FlushAsync. Desktop
// starts it on the thread pool so that the caller is not blocked. With multithreading off there is no other thread to
// run it on, so the task is built as TaskFactory.StartNew builds it and the default scheduler runs it in place: its
// outcome (the result, the exception, or cancellation by the token) is the one StartNew's task would have, and the
// caller does not wait for a later turn of the event loop to see it.
internal static class AsyncOverSync
{
    internal static Task Run(Action<object?> action, object? state, CancellationToken cancellationToken)
    {
        if (RuntimeFeature.IsMultithreadingSupported)
        {
            return Task.Factory.StartNew(action, state, cancellationToken, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
        }

        var task = new Task((Delegate)action, state, cancellationToken, TaskCreationOptions.DenyChildAttach, true);
        task.StartFromFactory(TaskScheduler.Default, tryInline: true);
        return task;
    }

    internal static Task<TResult> Run<TResult>(Func<object?, TResult> function, object? state, CancellationToken cancellationToken)
    {
        if (RuntimeFeature.IsMultithreadingSupported)
        {
            return Task<TResult>.Factory.StartNew(function, state, cancellationToken, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
        }

        var task = new Task<TResult>((Delegate)function, state, cancellationToken, TaskCreationOptions.DenyChildAttach, true);
        task.StartFromFactory(TaskScheduler.Default, tryInline: true);
        return task;
    }
}
