// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Net.Sockets.Tests;

// Socket.ReceiveTimeout and SendTimeout, also as TcpClient and NetworkStream set them: a blocking transfer still
// waiting at the timeout fails with SocketError.TimedOut, and the socket stays connected and usable, as upstream's
// Unix sockets leave it (Socket.UpdateStatusAfterSocketError does not disconnect on TimedOut). Desktop .NET runs the
// same tests.
public sealed class SocketTimeoutTests
{
    private const int Timeout = 300;

    // Generous: the host's timer and the test machine's load both add to how late a timeout ends.
    private const int Margin = 2_000;

    [Test]
    public async Task TimeoutsReadBackAsSet()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await Assert.That(socket.ReceiveTimeout).IsEqualTo(0);
        await Assert.That(socket.SendTimeout).IsEqualTo(0);
        socket.ReceiveTimeout = 1234;
        socket.SendTimeout = 5678;
        await Assert.That(socket.ReceiveTimeout).IsEqualTo(1234);
        await Assert.That(socket.SendTimeout).IsEqualTo(5678);
        socket.ReceiveTimeout = -1;
        socket.SendTimeout = 0;
        await Assert.That(socket.ReceiveTimeout).IsEqualTo(0);
        await Assert.That(socket.SendTimeout).IsEqualTo(0);
        await Assert.That(() => socket.ReceiveTimeout = -2).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AReceiveFromASilentPeerTimesOutAndTheSocketStaysUsable()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        {
            client.ReceiveTimeout = Timeout;
            var clock = Stopwatch.StartNew();
            var error = Receive(client, new byte[16], out _);
            var elapsed = clock.ElapsedMilliseconds;
            await Assert.That(error).IsEqualTo(SocketError.TimedOut);
            await Assert.That(elapsed).IsGreaterThanOrEqualTo(Timeout - 50);
            await Assert.That(elapsed).IsLessThan(Timeout + Margin);
            await Assert.That(client.Connected).IsTrue();

            // The cancelled read leaves the stream where it was: the next one gets the peer's bytes.
            server.Send(Encoding.ASCII.GetBytes("late"));
            var buffer = new byte[16];
            var received = client.Receive(buffer);
            await Assert.That(Encoding.ASCII.GetString(buffer, 0, received)).IsEqualTo("late");
        }
    }

    [Test]
    public async Task AReceiveWithDataReadyIgnoresItsTimeout()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        {
            client.ReceiveTimeout = Timeout;
            server.Send(Encoding.ASCII.GetBytes("ready"));
            var buffer = new byte[16];
            var received = client.Receive(buffer);
            await Assert.That(Encoding.ASCII.GetString(buffer, 0, received)).IsEqualTo("ready");
        }
    }

    [Test]
    public async Task ANetworkStreamReadTimesOutWithAnIOException()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        using (var stream = new NetworkStream(client, ownsSocket: false))
        {
            stream.ReadTimeout = Timeout;
            await Assert.That(stream.ReadTimeout).IsEqualTo(Timeout);
            IOException? failure = null;
            try
            {
                _ = stream.Read(new byte[16], 0, 16);
            }
            catch (IOException e)
            {
                failure = e;
            }

            await Assert.That(failure).IsNotNull();
            await Assert.That((failure!.InnerException as SocketException)?.SocketErrorCode).IsEqualTo(SocketError.TimedOut);
        }
    }

    [Test]
    public async Task NetworkStreamTimeoutsReadBackAsSet()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        using (var stream = new NetworkStream(client, ownsSocket: false))
        {
            await Assert.That(stream.ReadTimeout).IsEqualTo(-1);
            await Assert.That(stream.WriteTimeout).IsEqualTo(-1);
            stream.ReadTimeout = 1234;
            stream.WriteTimeout = 5678;
            await Assert.That(stream.ReadTimeout).IsEqualTo(1234);
            await Assert.That(stream.WriteTimeout).IsEqualTo(5678);
            await Assert.That(client.ReceiveTimeout).IsEqualTo(1234);
            await Assert.That(client.SendTimeout).IsEqualTo(5678);
            stream.ReadTimeout = global::System.Threading.Timeout.Infinite;
            await Assert.That(stream.ReadTimeout).IsEqualTo(-1);
            await Assert.That(() => stream.WriteTimeout = 0).Throws<ArgumentOutOfRangeException>();
        }
    }

    [Test]
    public async Task ATcpClientReadTimesOutAndStaysConnected()
    {
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync((IPEndPoint)listener.LocalEndPoint!);
        using var server = await listener.AcceptAsync();
        tcp.ReceiveTimeout = Timeout;
        tcp.SendTimeout = 5678;
        await Assert.That(tcp.ReceiveTimeout).IsEqualTo(Timeout);
        await Assert.That(tcp.SendTimeout).IsEqualTo(5678);
        var clock = Stopwatch.StartNew();
        IOException? failure = null;
        try
        {
            _ = tcp.GetStream().Read(new byte[16], 0, 16);
        }
        catch (IOException e)
        {
            failure = e;
        }

        var elapsed = clock.ElapsedMilliseconds;
        await Assert.That(failure).IsNotNull();
        await Assert.That((failure!.InnerException as SocketException)?.SocketErrorCode).IsEqualTo(SocketError.TimedOut);
        await Assert.That(elapsed).IsGreaterThanOrEqualTo(Timeout - 50);
        await Assert.That(elapsed).IsLessThan(Timeout + Margin);
        await Assert.That(tcp.Connected).IsTrue();
    }

    [Test]
    public async Task ATimeoutSetByOptionNameEndsAReceive()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        {
            client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, Timeout);
            await Assert.That(client.ReceiveTimeout).IsEqualTo(Timeout);
            await Assert.That(Receive(client, new byte[16], out _)).IsEqualTo(SocketError.TimedOut);
        }
    }

    // The peer never reads, so the host's buffers fill and a send waits until its timeout.
    [Test]
    public async Task ASendToAPeerThatNeverReadsTimesOut()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        {
            client.SendTimeout = Timeout;
            var chunk = new byte[1 << 20];
            var error = SocketError.Success;
            var clock = Stopwatch.StartNew();
            for (var i = 0; i < 256 && error == SocketError.Success; i++)
            {
                client.Send(chunk, 0, chunk.Length, SocketFlags.None, out error);
            }

            await Assert.That(error).IsEqualTo(SocketError.TimedOut);
            await Assert.That(clock.ElapsedMilliseconds).IsLessThan(30_000);
        }
    }

    [Test]
    public async Task ADatagramReceiveTimesOut()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        socket.ReceiveTimeout = Timeout;
        EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
        SocketException? failure = null;
        var clock = Stopwatch.StartNew();
        try
        {
            _ = socket.ReceiveFrom(new byte[16], ref remote);
        }
        catch (SocketException e)
        {
            failure = e;
        }

        await Assert.That(failure?.SocketErrorCode).IsEqualTo(SocketError.TimedOut);
        await Assert.That(clock.ElapsedMilliseconds).IsLessThan(Timeout + Margin);

        // Still bound and usable: a datagram sent to it now arrives.
        using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        sender.SendTimeout = Timeout;
        sender.SendTo(Encoding.ASCII.GetBytes("dgram"), socket.LocalEndPoint!);
        var buffer = new byte[16];
        var received = socket.ReceiveFrom(buffer, ref remote);
        await Assert.That(Encoding.ASCII.GetString(buffer, 0, received)).IsEqualTo("dgram");
    }

    // 200 timed-out receives keep nothing: the managed heap stays flat, and the socket still carries bytes.
    [Test]
    public async Task TimedOutReceivesKeepNothing()
    {
        var (listener, client, server) = await Connect();
        using (listener)
        using (client)
        using (server)
        {
            client.ReceiveTimeout = 5;
            var buffer = new byte[16];
            for (var i = 0; i < (OperatingSystem.IsWasi() ? 20 : 1); i++)
            {
                _ = Receive(client, buffer, out _);
            }

            // Windows rounds a short receive timeout up to about half a second, so desktop runs a few.
            var count = OperatingSystem.IsWasi() ? 200 : 3;
            var before = GC.GetTotalMemory(true);
            for (var i = 0; i < count; i++)
            {
                await Assert.That(Receive(client, buffer, out _)).IsEqualTo(SocketError.TimedOut);
            }

            var growth = GC.GetTotalMemory(true) - before;
            await Assert.That(growth).IsLessThan(64 * 1024);
            server.Send(Encoding.ASCII.GetBytes("still"));
            client.ReceiveTimeout = 0;
            var received = client.Receive(buffer);
            await Assert.That(Encoding.ASCII.GetString(buffer, 0, received)).IsEqualTo("still");
        }
    }

    private static SocketError Receive(Socket socket, byte[] buffer, out int received)
    {
        received = socket.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
        return error;
    }

    private static async Task<(Socket Listener, Socket Client, Socket Server)> Connect()
    {
        var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(1);
        var accept = listener.AcceptAsync();
        var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await client.ConnectAsync(listener.LocalEndPoint!);
        return (listener, client, await accept);
    }
}
