// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// The token timers among an event loop's delays.
internal sealed class TokenTimers : ITokenTimers
{
    private readonly CommandWorldScheduler _loop;
    private readonly ITokenTimerClassifier _classifier;
    private readonly IWasiMonotonicNowInvoker _now;

    // What a timer last threw. Cancel wraps what a callback throws, but not every exception: one of a token whose WaitHandle
    // the program disposed comes as it is.
    internal static Exception? Failure;

    internal TokenTimers(CommandWorldScheduler loop, ITokenTimerClassifier classifier, IWasiMonotonicNowInvoker now)
    {
        _loop = loop ?? throw new ArgumentNullException();
        _classifier = classifier ?? throw new ArgumentNullException();
        _now = now ?? throw new ArgumentNullException();
    }

    public ulong Remaining()
    {
        if (Next() is not { } next)
        {
            return ITokenTimers.None;
        }

        var now = _now.Now();
        return next.Deadline > now ? next.Deadline - now : 0;
    }

    public void RunDue()
    {
        while (Next() is { } next && next.Deadline <= _now.Now())
        {
            try
            {
                next.RunNow();
            }
            catch (Exception exception)
            {
                Failure = exception;
                throw;
            }
        }
    }

    private CommandWorldDelay? Next() => _loop.EarliestDelay(_classifier.CancelsToken);
}
