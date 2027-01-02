// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

internal interface IWaitablePairAwaiter
{
    internal const int NoWaitable = 0;

    // Blocks until one of the two has an event and returns the event; the second may be NoWaitable.
    WaitableEvent AwaitEither(int first, int second);
}
