// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// The token timers among an event loop's delays.
internal sealed class TokenTimers : ITokenTimers
{
    private readonly CommandWorldScheduler _loop;
    private readonly ITokenTimerClassifier _classifier;
    private readonly IWasiMonotonicNowInvoker _now;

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
            next.RunNow();
        }
    }

    private CommandWorldDelay? Next() => _loop.EarliestDelay(_classifier.CancelsToken);
}
