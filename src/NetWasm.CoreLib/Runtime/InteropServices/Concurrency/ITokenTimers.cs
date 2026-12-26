// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

// The timers that cancel tokens, which a synchronous wait runs when they are due: the event loop, which runs every other
// timer, does not run meanwhile.
internal interface ITokenTimers
{
    internal const ulong None = ulong.MaxValue;

    // The nanoseconds until the next is due, or None.
    ulong Remaining();

    void RunDue();
}
