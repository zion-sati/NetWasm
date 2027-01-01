// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Network;

using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices.Concurrency;
using Imports = WasiNetworkImports;

// Socket.ReceiveTimeout and SendTimeout over WasiNetwork. A transfer here runs the network's own blocking call within a
// deadline; the network's waits then come here, and end by cancelling the copy or the call that is still in progress at
// the deadline. The host answers a cancel with what it had already done, so bytes and datagrams that came first are kept,
// and it no longer touches the buffers, which the caller then frees.
internal sealed class WasiNetworkTimeouts
{
    private readonly SocketDeadline _deadline;
    private readonly IInterruptibleAwaiter _copies;
    private readonly IInterruptibleSubtaskAwaiter _subtasks;
    private readonly Func<bool> _ended;

    internal WasiNetworkTimeouts(SocketDeadline deadline, IInterruptibleAwaiter copies, IInterruptibleSubtaskAwaiter subtasks)
    {
        _deadline = deadline ?? throw new ArgumentNullException();
        _copies = copies ?? throw new ArgumentNullException();
        _subtasks = subtasks ?? throw new ArgumentNullException();
        _ended = _deadline.HasPassed;
    }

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

    internal SocketError Receive(long socket, Span<byte> buffer, int timeout, out int bytesReceived)
    {
        using (_deadline.Start(timeout))
        {
            return PlatformServices.Network.Receive(socket, buffer, out bytesReceived);
        }
    }

    internal SocketError ReceiveFrom(long socket, Span<byte> buffer, int timeout, out int bytesReceived, out IPEndPoint? remoteEndPoint)
    {
        using (_deadline.Start(timeout))
        {
            return PlatformServices.Network.ReceiveFrom(socket, buffer, out bytesReceived, out remoteEndPoint);
        }
    }

    internal SocketError Send(long socket, ReadOnlySpan<byte> data, int timeout, out int bytesSent)
    {
        using (_deadline.Start(timeout))
        {
            return PlatformServices.Network.Send(socket, data, out bytesSent);
        }
    }

    internal SocketError SendTo(long socket, ReadOnlySpan<byte> data, IPEndPoint? remoteEndPoint, int timeout, out int bytesSent)
    {
        using (_deadline.Start(timeout))
        {
            return PlatformServices.Network.SendTo(socket, data, remoteEndPoint, out bytesSent);
        }
    }

    // A blocked copy's result, or the cancelled copy's.
    internal uint AwaitRead(int readable) =>
        _copies.TryAwait(readable, _ended, out var progress) ? progress : unchecked((uint)Imports.CancelReadBytes(readable));

    internal uint AwaitWrite(int writable) =>
        _copies.TryAwait(writable, _ended, out var progress) ? progress : unchecked((uint)Imports.CancelWriteBytes(writable));

    // Whether the call of this status returned, so its result is there; false when it was cancelled first.
    internal bool AwaitReturn(int status) => _subtasks.AwaitFinalState(status, _ended) == PlatformServices.SubtaskReturned;
}
