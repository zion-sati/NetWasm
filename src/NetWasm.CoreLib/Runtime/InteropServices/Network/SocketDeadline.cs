// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Network;

using System.Runtime.InteropServices.Concurrency;

// The time a blocking socket call may still take, as the one timer its waits watch: every wait of the call shares it, so
// a peer that lets the call progress a little at a time does not extend it. There is none outside such a call.
internal sealed class SocketDeadline : ITokenTimers, IDisposable
{
    private const ulong NanosecondsPerMillisecond = 1_000_000;

    private readonly IWasiMonotonicNowInvoker _now;
    private ulong _deadline = ITokenTimers.None;
    private bool _passed;

    internal SocketDeadline(IWasiMonotonicNowInvoker now) => _now = now ?? throw new ArgumentNullException();

    // Begins a call, which disposing the deadline ends. The timeout is positive.
    internal SocketDeadline Start(int milliseconds)
    {
        _deadline = _now.Now() + unchecked((ulong)milliseconds) * NanosecondsPerMillisecond;
        return this;
    }

    internal bool HasPassed() => _passed;

    public ulong Remaining()
    {
        if (_deadline == ITokenTimers.None)
        {
            return ITokenTimers.None;
        }

        var now = _now.Now();
        return _deadline > now ? _deadline - now : 0;
    }

    public void RunDue() => _passed = true;

    public void Dispose()
    {
        _deadline = ITokenTimers.None;
        _passed = false;
    }
}
