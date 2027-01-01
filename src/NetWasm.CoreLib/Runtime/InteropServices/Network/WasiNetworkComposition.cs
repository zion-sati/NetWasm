// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Network;

using System.Runtime.InteropServices.Concurrency;

// Composes WasiPlatform's network over the shared waits and canonical buffers.
internal static class WasiNetworkComposition
{
    internal static WasiNetwork Create()
    {
        var awaiter = WasiPlatformServicesComposition.CreateWaitableEventAwaiter();
        return new WasiNetwork(
            new SubtaskReturnAwaiter(awaiter, new WasiSubtaskDropInvoker()),
            awaiter,
            new CanonicalBufferAllocator());
    }

    // The waits are those a synchronous call's token timers end, over the socket's deadline instead.
    internal static WasiNetworkTimeouts CreateTimeouts()
    {
        var clock = WasiPlatformServicesComposition.CreateMonotonicWait();
        var cancel = new WasiSubtaskCancelInvoker();
        var drop = new WasiSubtaskDropInvoker();
        var deadline = new SocketDeadline((IWasiMonotonicNowInvoker)clock);
        var awaiter = new TokenTimedAwaiter(
            WasiPlatformServicesComposition.CreateWaitableEventAwaiter(), deadline, clock, cancel, drop);
        return new WasiNetworkTimeouts(
            new TimedSocketTransfers(deadline),
            new TimedSocketWaits(deadline, awaiter, new InterruptibleSubtaskAwaiter(awaiter, cancel, drop)));
    }
}
