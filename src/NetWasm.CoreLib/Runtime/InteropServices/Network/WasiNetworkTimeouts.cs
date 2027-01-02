// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Network;

// Socket.ReceiveTimeout and SendTimeout over WasiNetwork: a transfer runs the network's own blocking call within a deadline
// (TimedSocketTransfers), and the network's waits then end at that deadline (TimedSocketWaits).
internal sealed class WasiNetworkTimeouts(TimedSocketTransfers transfers, TimedSocketWaits waits)
{
    // Null until the program first sets a timeout. A program carries this if it sets one, or if it calls the public
    // SetSocketOption in a way the compiler can't tell apart from setting one. In any other, the compiler reads null and drops
    // every use (UnwrittenStaticFieldProgramReducer): a field, not a property, so at the levels that inline nothing too.
    // A hot-reload build keeps the field, and so the support, in a program that uses sockets.
    internal static WasiNetworkTimeouts? Shared;

    // Whether the platform's network can end a transfer at a timeout. One of the platform's own cannot: the public
    // INetwork has no way to ask it.
    internal static bool TryEnable()
    {
        if (PlatformServices.Network is not WasiNetwork)
        {
            return false;
        }

        Shared ??= WasiNetworkComposition.CreateTimeouts();
        return true;
    }

    internal TimedSocketTransfers Transfers => transfers;

    internal TimedSocketWaits Waits => waits;
}
