// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Network;

using System.Net;
using System.Net.Sockets;

// The network's blocking transfers, each within a timeout, which is positive.
internal sealed class TimedSocketTransfers(SocketDeadline deadline)
{
    internal SocketError Receive(long socket, Span<byte> buffer, int timeout, out int bytesReceived)
    {
        using (deadline.Start(timeout))
        {
            return PlatformServices.Network.Receive(socket, buffer, out bytesReceived);
        }
    }

    internal SocketError ReceiveFrom(long socket, Span<byte> buffer, int timeout, out int bytesReceived, out IPEndPoint? remoteEndPoint)
    {
        using (deadline.Start(timeout))
        {
            return PlatformServices.Network.ReceiveFrom(socket, buffer, out bytesReceived, out remoteEndPoint);
        }
    }

    internal SocketError Send(long socket, ReadOnlySpan<byte> data, int timeout, out int bytesSent)
    {
        using (deadline.Start(timeout))
        {
            return PlatformServices.Network.Send(socket, data, out bytesSent);
        }
    }

    internal SocketError SendTo(long socket, ReadOnlySpan<byte> data, IPEndPoint? remoteEndPoint, int timeout, out int bytesSent)
    {
        using (deadline.Start(timeout))
        {
            return PlatformServices.Network.SendTo(socket, data, remoteEndPoint, out bytesSent);
        }
    }
}
