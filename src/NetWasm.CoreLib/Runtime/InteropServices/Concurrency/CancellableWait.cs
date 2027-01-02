// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.InteropServices.Concurrency;

// A wait for a subtask or a copy that can end early. The host's event completes it with the outcome it carries, or
// cancelling it does with the outcome the host then reports: work the host had already finished keeps its result.
internal sealed class CancellableWait
{
    private readonly TaskCompletionSource<int> _completion = new();
    private readonly CommandWorldScheduler _loop;
    private Func<int>? _cancel;
    private CancellationTokenRegistration _registration;

    private CancellableWait(CommandWorldScheduler loop) => _loop = loop;

    internal Task<int> Completion => _completion.Task;

    // The outcome is the subtask's final state.
    internal static CancellableWait ForSubtask(CommandWorldScheduler loop, int subtask)
    {
        var wait = new CancellableWait(loop);
        var work = loop.TrackSubtask(wait.Complete, subtask);
        wait._cancel = () => loop.CancelSubtask(work);
        return wait;
    }

    // The outcome is the copy's result; `cancelCopy` cancels a copy in progress and gives its result.
    internal static CancellableWait ForCopy(CommandWorldScheduler loop, int waitable, Func<int> cancelCopy)
    {
        var wait = new CancellableWait(loop);
        var work = loop.TrackCopy(payload => wait.Complete(unchecked((int)payload)), waitable);
        wait._cancel = () => loop.CancelCopy(work, cancelCopy);
        return wait;
    }

    // Its token cancels it at once.
    internal Task<int> EndWith(CancellationToken cancellationToken)
    {
        // The callbacks need no execution context, whose capture would link it into every program that cancels.
        _registration = cancellationToken.UnsafeRegister(static wait => ((CancellableWait)wait!).Cancel(), this);
        return Completion;
    }

    // Its token cancels it from the event loop, for a caller that may be in a synchronous export, which must not wait
    // for the host to end the work.
    internal Task<int> EndFromLoopWith(CancellationToken cancellationToken)
    {
        _registration = cancellationToken.UnsafeRegister(static wait => ((CancellableWait)wait!).CancelFromLoop(), this);
        return Completion;
    }

    internal void CancelFromLoop() => _loop.Post(Cancel);

    internal void Cancel()
    {
        if (!_completion.Task.IsCompleted)
        {
            Complete(_cancel!());
        }
    }

    internal void Complete(int outcome)
    {
        _registration.Dispose();
        _completion.TrySetResult(outcome);
    }
}
