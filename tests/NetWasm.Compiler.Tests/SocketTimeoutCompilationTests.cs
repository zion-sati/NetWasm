// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Socket.ReceiveTimeout and SendTimeout (and TcpClient's and NetworkStream's, which set them) over wasi:sockets in
// Wasmtime: a blocking transfer still waiting at its timeout fails with SocketError.TimedOut, and the socket stays
// connected and usable, as upstream's Unix sockets leave it
// (Socket.UpdateStatusAfterSocketError keeps the connection on TimedOut, and SocketAsyncContext.Unix's
// PerformSyncOperation cancels the one operation and goes on). Both ends are in the program; the peer simply doesn't
// send, or doesn't read. SocketTimeoutPeerCompilationTests has the other peers.
// tests/libraries/System.Net.Sockets.Tests/SocketTimeoutTests.cs runs most of the cases on desktop.
public sealed class SocketTimeoutCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.IO;
        using System.Net;
        using System.Net.Sockets;
        using System.Text;

        public static class Program
        {
            private const int Timeout = 300;

            private static void Case(string name, Func<string> body)
            {
                var clock = Stopwatch.StartNew();
                string outcome;
                try
                {
                    outcome = body();
                }
                catch (Exception e)
                {
                    outcome = "failed " + e.Message;
                }

                Console.WriteLine($"{name}: {outcome}");
                Console.Error.WriteLine($"{name}: {clock.Elapsed.TotalMilliseconds:F1} ms");
            }

            // On time: not before the timeout, and well before a stalled transfer would end on its own.
            private static string Timed(Stopwatch clock) =>
                clock.ElapsedMilliseconds >= Timeout - 20 && clock.ElapsedMilliseconds < Timeout + 2_000 ? "on time" : $"at {clock.ElapsedMilliseconds} ms";

            private static SocketError Error(Func<int> transfer)
            {
                try
                {
                    transfer();
                    return SocketError.Success;
                }
                catch (SocketException e)
                {
                    return e.SocketErrorCode;
                }
            }

            private static (Socket Listener, Socket Client, Socket Server) Connect()
            {
                var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen(1);
                var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                client.Connect(listener.LocalEndPoint!);
                return (listener, client, listener.Accept());
            }

            public static int Main()
            {
                Case("options read back", () =>
                {
                    using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    var initial = $"{socket.ReceiveTimeout} {socket.SendTimeout}";
                    socket.ReceiveTimeout = 1234;
                    socket.SendTimeout = 5678;
                    var set = $"{socket.ReceiveTimeout} {socket.SendTimeout}";
                    socket.ReceiveTimeout = -1;
                    var reset = $"{socket.ReceiveTimeout}";
                    string ByName(SocketOptionName name)
                    {
                        try
                        {
                            socket.SetSocketOption(SocketOptionLevel.Socket, name, -1);
                            return "accepted -1";
                        }
                        catch (SocketException e)
                        {
                            return e.SocketErrorCode.ToString();
                        }
                    }

                    try
                    {
                        socket.ReceiveTimeout = -2;
                        return "accepted -2";
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        return $"{initial}, {set}, {reset}, rejects -2, by name {ByName(SocketOptionName.ReceiveTimeout)} {ByName(SocketOptionName.SendTimeout)}";
                    }
                });
                Case("receive from a silent peer", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.ReceiveTimeout = Timeout;
                        var clock = Stopwatch.StartNew();
                        SocketError error;
                        try
                        {
                            client.Receive(new byte[16]);
                            return "received";
                        }
                        catch (SocketException e)
                        {
                            error = e.SocketErrorCode;
                        }

                        var timing = Timed(clock);
                        // The cancelled read leaves the stream where it was: the next read gets the peer's bytes.
                        server.Send(Encoding.ASCII.GetBytes("late"));
                        var buffer = new byte[16];
                        var received = client.Receive(buffer);
                        return $"{error} {timing}, connected {client.Connected}, then {Encoding.ASCII.GetString(buffer, 0, received)}";
                    }
                });
                Case("receive with data ready", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.ReceiveTimeout = Timeout;
                        server.Send(Encoding.ASCII.GetBytes("ready"));
                        var buffer = new byte[16];
                        var received = client.Receive(buffer);
                        return Encoding.ASCII.GetString(buffer, 0, received);
                    }
                });
                Case("NetworkStream read", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    using (var stream = new NetworkStream(client, ownsSocket: false))
                    {
                        stream.ReadTimeout = Timeout;
                        try
                        {
                            stream.Read(new byte[16], 0, 16);
                            return "read";
                        }
                        catch (IOException e)
                        {
                            return $"IOException {(e.InnerException as SocketException)?.SocketErrorCode}";
                        }
                    }
                });
                Case("NetworkStream timeouts read back", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    using (var stream = new NetworkStream(client, ownsSocket: false))
                    {
                        var initial = $"{stream.ReadTimeout} {stream.WriteTimeout}";
                        stream.ReadTimeout = 1234;
                        stream.WriteTimeout = 5678;
                        var set = $"{stream.ReadTimeout} {stream.WriteTimeout} {client.ReceiveTimeout} {client.SendTimeout}";
                        stream.ReadTimeout = System.Threading.Timeout.Infinite;
                        var reset = $"{stream.ReadTimeout}";
                        try
                        {
                            stream.WriteTimeout = 0;
                            return $"{initial}, {set}, {reset}, takes 0";
                        }
                        catch (ArgumentOutOfRangeException)
                        {
                            return $"{initial}, {set}, {reset}, rejects 0";
                        }
                    }
                });
                Case("TcpClient read", () =>
                {
                    using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                    listener.Listen(1);
                    using var tcp = new TcpClient();
                    tcp.Connect((IPEndPoint)listener.LocalEndPoint!);
                    using var server = listener.Accept();
                    tcp.ReceiveTimeout = Timeout;
                    tcp.SendTimeout = 5678;
                    var clock = Stopwatch.StartNew();
                    try
                    {
                        tcp.GetStream().Read(new byte[16], 0, 16);
                        return "read";
                    }
                    catch (IOException e)
                    {
                        return $"{tcp.ReceiveTimeout} {tcp.SendTimeout}, IOException {(e.InnerException as SocketException)?.SocketErrorCode} {Timed(clock)}, connected {tcp.Connected}";
                    }
                });
                // The peer never reads, so the host's buffers fill and a send waits until its timeout.
                Case("send to a peer that never reads", () =>
                {
                    var (listener, client, server) = Connect();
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

                        return $"{error}{(clock.ElapsedMilliseconds < 30_000 ? "" : " late")}";
                    }
                });
                // The send that times out may have sent a part. What the peer gets is the bytes in order up to there, none
                // lost or repeated, and the connection still sends.
                Case("send again after a timeout", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.SendTimeout = Timeout;
                        var chunk = new byte[1 << 20];
                        var sent = 0L;
                        var error = SocketError.Success;
                        while (sent < 256L << 20)
                        {
                            for (var i = 0; i < chunk.Length; i++) chunk[i] = (byte)((sent + i) % 251);
                            client.Send(chunk, 0, chunk.Length, SocketFlags.None, out error);
                            if (error != SocketError.Success) break;
                            sent += chunk.Length;
                        }

                        server.ReceiveTimeout = Timeout;
                        var received = 0L;
                        var ordered = true;
                        var drained = SocketError.Success;
                        while (true)
                        {
                            var count = server.Receive(chunk, 0, chunk.Length, SocketFlags.None, out drained);
                            if (drained != SocketError.Success || count == 0) break;
                            for (var i = 0; i < count; i++) ordered &= chunk[i] == (byte)((received + i) % 251);
                            received += count;
                        }

                        client.Send(new byte[] { 252, 253, 254 });
                        var last = new byte[3];
                        for (var read = 0; read < last.Length;) read += server.Receive(last, read, last.Length - read, SocketFlags.None);
                        var whole = received >= sent && received < sent + chunk.Length;
                        return $"{error}, {(whole ? "a part of the last" : $"{received} of {sent}")}, ordered {ordered}, drained {drained}, then {last[0]} {last[1]} {last[2]}";
                    }
                });
                Case("every receive", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.ReceiveTimeout = 50;
                        EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        var buffer = new byte[4];
                        var lists = new List<ArraySegment<byte>> { new(buffer, 0, 1), new(buffer, 1, 3) };
                        var timedOut = $"{Error(() => client.Receive(buffer))} {Error(() => client.Receive(buffer.AsSpan()))} " +
                            $"{Error(() => client.Receive(lists))} {Error(() => client.ReceiveFrom(buffer, ref remote))}";
                        server.Send(new byte[] { 1, 2, 3, 4 });
                        var first = client.Receive(buffer.AsSpan(0, 1));
                        var rest = client.Receive(lists);
                        return $"{timedOut}, then {first} {rest}";
                    }
                });
                Case("every send", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.SendTimeout = Timeout;
                        var chunk = new byte[1 << 20];
                        var lists = new List<ArraySegment<byte>> { new(chunk, 0, 1), new(chunk, 1, chunk.Length - 1) };
                        for (var i = 0; i < 256; i++)
                        {
                            client.Send(chunk, 0, chunk.Length, SocketFlags.None, out var error);
                            if (error != SocketError.Success) break;
                        }

                        client.SendTimeout = 50;
                        return $"{Error(() => client.Send(chunk))} {Error(() => client.Send(chunk.AsSpan()))} {Error(() => client.Send(lists))} " +
                            $"{Error(() => client.SendTo(chunk, listener.LocalEndPoint!))}, connected {client.Connected}";
                    }
                });
                Case("timeouts set by option name", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, Timeout);
                        client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendTimeout, true);
                        var clock = Stopwatch.StartNew();
                        var error = Error(() => client.Receive(new byte[1]));
                        return $"{client.ReceiveTimeout} {client.SendTimeout}, {error} {Timed(clock)}";
                    }
                });
                // The options that are no timeouts take a path of their own (Socket.SetOption).
                Case("other options", () =>
                {
                    using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    socket.NoDelay = true;
                    socket.Ttl = 64;
                    socket.SendBufferSize = 65536;
                    socket.ReceiveBufferSize = 65536;
                    using var dual = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
                    dual.DualMode = true;
                    using var tcp = new TcpClient(AddressFamily.InterNetwork) { SendBufferSize = 65536, ReceiveBufferSize = 65536 };
                    var sized = socket.SendBufferSize > 0 && socket.ReceiveBufferSize > 0 && tcp.SendBufferSize > 0 && tcp.ReceiveBufferSize > 0;
                    return $"{socket.NoDelay} {socket.Ttl} {dual.DualMode} {sized}";
                });
                Case("datagram receive", () =>
                {
                    using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                    socket.ReceiveTimeout = Timeout;
                    EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    var clock = Stopwatch.StartNew();
                    SocketError error;
                    try
                    {
                        socket.ReceiveFrom(new byte[16], ref remote);
                        return "received";
                    }
                    catch (SocketException e)
                    {
                        error = e.SocketErrorCode;
                    }

                    var timing = Timed(clock);
                    using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    // A datagram send with a timeout takes the timed path and completes at once.
                    sender.SendTimeout = Timeout;
                    sender.SendTo(Encoding.ASCII.GetBytes("dgram"), socket.LocalEndPoint!);
                    var buffer = new byte[16];
                    var received = socket.ReceiveFrom(buffer, ref remote);
                    var flags = SocketFlags.None;
                    var message = Error(() => socket.ReceiveMessageFrom(buffer, 0, buffer.Length, ref flags, ref remote, out _));
                    return $"{error} {timing}, then {Encoding.ASCII.GetString(buffer, 0, received)}, message {message}";
                });
                Case("200 timed-out receives", () =>
                {
                    var (listener, client, server) = Connect();
                    using (listener)
                    using (client)
                    using (server)
                    {
                        client.ReceiveTimeout = 5;
                        var buffer = new byte[16];
                        for (var i = 0; i < 20; i++)
                        {
                            client.Receive(buffer, 0, buffer.Length, SocketFlags.None, out _);
                        }

                        var before = GC.GetTotalMemory(true);
                        var timedOut = 0;
                        for (var i = 0; i < 200; i++)
                        {
                            client.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                            timedOut += error == SocketError.TimedOut ? 1 : 0;
                        }

                        var growth = GC.GetTotalMemory(true) - before;
                        Console.Error.WriteLine($"200 timed-out receives: {growth} bytes kept");
                        server.Send(Encoding.ASCII.GetBytes("still"));
                        client.ReceiveTimeout = 0;
                        var received = client.Receive(buffer);
                        return $"{timedOut} timed out, {(growth < 64 * 1024 ? "flat" : growth + " bytes kept")}, then {Encoding.ASCII.GetString(buffer, 0, received)}";
                    }
                });
                // A probe for leaked host handles: a resource or waitable left behind by the 200 receives would push
                // the next socket's host handles up. Printed for the record; the bound is in the test.
                using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    Console.Error.WriteLine($"probe socket handle {probe.Handle}");
                }

                return 0;
            }
        }
        """;

    // What desktop .NET's Unix socket code, which NetWasm's follows, does for the same program; the TUnit twin in
    // tests/libraries runs most of them on desktop .NET.
    private const string Expected = """
        options read back: 0 0, 1234 5678, 0, rejects -2, by name InvalidArgument InvalidArgument
        receive from a silent peer: TimedOut on time, connected True, then late
        receive with data ready: ready
        NetworkStream read: IOException TimedOut
        NetworkStream timeouts read back: -1 -1, 1234 5678 1234 5678, -1, rejects 0
        TcpClient read: 300 5678, IOException TimedOut on time, connected True
        send to a peer that never reads: TimedOut
        send again after a timeout: TimedOut, a part of the last, ordered True, drained TimedOut, then 252 253 254
        every receive: TimedOut TimedOut TimedOut TimedOut, then 1 3
        every send: TimedOut TimedOut TimedOut TimedOut, connected True
        timeouts set by option name: 300 1, TimedOut on time
        other options: True 64 True True
        datagram receive: TimedOut on time, then dgram, message TimedOut
        200 timed-out receives: 200 timed out, flat, then still

        """;

    [Fact]
    public Task ABlockingTransferGivesUpAtItsTimeoutAndTheSocketStaysUsable() =>
        SocketTimeoutPrograms.Run(Source, ManagedExecutableCompletionShape.Synchronous, Expected);

    // On its own, since SendFile brings the file system in. Each chunk has the whole timeout, as each of Unix's sendfile
    // calls does. The file is larger than the host's buffers, and the peer never reads.
    private const string SendFileSource = """
        using System;
        using System.Net;
        using System.Net.Sockets;

        public static class Program
        {
            public static int Main()
            {
                using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen(1);
                using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                client.Connect(listener.LocalEndPoint!);
                using var server = listener.Accept();
                client.SendTimeout = 300;
                try
                {
                    client.SendFile("/data/large.bin");
                    Console.WriteLine("sent");
                }
                catch (SocketException e)
                {
                    Console.WriteLine($"{e.SocketErrorCode}, connected {client.Connected}");
                }

                return 0;
            }
        }
        """;

    [Fact]
    public async Task SendFileGivesUpWhenThePeerStopsReading()
    {
        using var assets = TestAssets.Create();
        var data = Path.Combine(assets.Directory, "data");
        Directory.CreateDirectory(data);
        using (var file = File.Create(Path.Combine(data, "large.bin")))
        {
            file.SetLength(256L << 20);
        }

        await SocketTimeoutPrograms.Run(assets, SendFileSource, ManagedExecutableCompletionShape.Synchronous, "TimedOut, connected True\n",
            "--dir", $"{data}::/data");
    }
}
