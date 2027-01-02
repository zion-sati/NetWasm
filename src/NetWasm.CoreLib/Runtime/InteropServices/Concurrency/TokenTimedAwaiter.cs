// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// A synchronous wait that also waits for the next token timer, in a wait-for subtask of its own, and runs it when it is
// due. Whoever the token cancels then ends the wait.
internal sealed class TokenTimedAwaiter : IInterruptibleAwaiter
{
    private const int Returned = 2;

    private readonly IWaitablePairAwaiter _awaiter;
    private readonly ITokenTimers _timers;
    private readonly IWasiMonotonicWaitInvoker _clock;
    private readonly IWasiSubtaskCancelInvoker _cancel;
    private readonly IWasiSubtaskDropInvoker _drop;

    internal TokenTimedAwaiter(
        IWaitablePairAwaiter awaiter,
        ITokenTimers timers,
        IWasiMonotonicWaitInvoker clock,
        IWasiSubtaskCancelInvoker cancel,
        IWasiSubtaskDropInvoker drop)
    {
        _awaiter = awaiter ?? throw new ArgumentNullException();
        _timers = timers ?? throw new ArgumentNullException();
        _clock = clock ?? throw new ArgumentNullException();
        _cancel = cancel ?? throw new ArgumentNullException();
        _drop = drop ?? throw new ArgumentNullException();
    }

    public bool TryAwait(int waitable, Func<bool> ended, out uint payload)
    {
        // Before a timer starts or the wait has ended: cancelling either operation waits for the host too, which traps
        // where the program cannot wait.
        WebAssembly.SynchronousExportScope.RequireWait();
        while (!ended())
        {
            var remaining = _timers.Remaining();
            if (remaining == 0)
            {
                _timers.RunDue();
                continue;
            }

            var waited = remaining == ITokenTimers.None
                ? _awaiter.AwaitEither(waitable, IWaitablePairAwaiter.NoWaitable)
                : AwaitFor(remaining, waitable);
            if (waited.Waitable == waitable)
            {
                payload = waited.Payload;
                return true;
            }
        }

        payload = 0;
        return false;
    }

    // The waitable's event, or another one if it has none within the time.
    private WaitableEvent AwaitFor(ulong nanoseconds, int waitable)
    {
        var status = _clock.WaitFor(nanoseconds);
        if ((status & 0xF) == Returned)
        {
            return default;
        }

        var timer = status >> 4;
        var returned = false;
        try
        {
            var waited = _awaiter.AwaitEither(waitable, timer);
            returned = waited.Waitable == timer && waited.Payload == Returned;
            return waited;
        }
        finally
        {
            if (!returned)
            {
                _cancel.Cancel(timer);
            }

            _drop.Drop(timer);
        }
    }
}
