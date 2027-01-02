// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// Synchronous waits where no token has a timer: nothing ends one early.
internal sealed class UninterruptedAwaiter : IInterruptibleAwaiter
{
    private readonly IWaitableEventAwaiter _awaiter;

    internal UninterruptedAwaiter(IWaitableEventAwaiter awaiter) =>
        _awaiter = awaiter ?? throw new ArgumentNullException();

    public bool TryAwait(int waitable, Func<bool> ended, out uint payload)
    {
        payload = _awaiter.Await(waitable);
        return true;
    }
}
