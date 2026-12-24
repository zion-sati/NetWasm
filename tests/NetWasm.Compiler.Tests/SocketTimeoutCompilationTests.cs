// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Net;
using System.Net.Sockets;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Socket.ReceiveTimeout and SendTimeout (and TcpClient's and NetworkStream's, which set them) over wasi:sockets in
// Wasmtime: a blocking transfer still waiting at its timeout fails with SocketError.TimedOut, and the socket stays
// connected and usable, as upstream's Unix sockets leave it
// (Socket.UpdateStatusAfterSocketError keeps the connection on TimedOut, and SocketAsyncContext.Unix's
// PerformSyncOperation cancels the one operation and goes on). Both ends are in the program; the peer simply doesn't
// send, or doesn't read. In ATimeoutHoldsAgainstASlowPeerAndLosesNoBytes and
// EveryTransferWaitsForItsPeerWithoutATimeoutAndWithinOne the test is the peer.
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
                    try
                    {
                        socket.ReceiveTimeout = -2;
                        return "accepted -2";
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        return $"{initial}, {set}, {reset}, rejects -2";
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
        options read back: 0 0, 1234 5678, 0, rejects -2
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
        Run(Source, ManagedExecutableCompletionShape.Synchronous, Expected);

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

        await Run(assets, SendFileSource, ManagedExecutableCompletionShape.Synchronous, "TimedOut, connected True\n",
            "--dir", $"{data}::/data");
    }

    // The peers are the test's own (Peers): what they do while the program's only thread waits cannot be in the program.
    private const string PeersSource = """
        using System;
        using System.Diagnostics;
        using System.Net;
        using System.Net.Sockets;
        using System.Threading.Tasks;

        public static class Program
        {
            private static Socket Connect(char peer)
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(new IPEndPoint(IPAddress.Loopback, int.Parse(Environment.GetEnvironmentVariable("PEER_PORT")!)));
                socket.Send(new[] { (byte)peer });
                return socket;
            }

            // Reads the dripping peer to its end, with each receive's timeout from the caller.
            private static string Drip(Func<int, int> timeout, bool expectTimeouts)
            {
                using var socket = Connect('d');
                var buffer = new byte[64];
                var next = 0;
                var timedOut = 0;
                var ordered = true;
                for (var call = 0; ; call++)
                {
                    socket.ReceiveTimeout = timeout(call);
                    var count = socket.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                    if (error == SocketError.TimedOut)
                    {
                        timedOut++;
                        continue;
                    }

                    if (error != SocketError.Success) return error.ToString();
                    if (count == 0) break;
                    for (var i = 0; i < count; i++) ordered &= buffer[i] == (byte)next++;
                }

                return $"{next} bytes, ordered {ordered}, timed out as expected {timedOut > 0 == expectTimeouts}";
            }

            public static async Task<int> Main()
            {
                // A byte ends a receive, so a peer that drips cannot hold one longer than its silence.
                Console.WriteLine($"dripping peer: {Drip(_ => 10_000, false)}");
                // Bytes keep arriving as a receive's time runs out: whichever comes first, none is lost.
                Console.WriteLine($"bytes at the deadline: {Drip(call => 1 + call % 30, true)}");
                using (var socket = Connect('c'))
                {
                    socket.ReceiveTimeout = 10_000;
                    Console.WriteLine($"peer closes first: {socket.Receive(new byte[8])}");
                }

                using (var socket = Connect('l'))
                {
                    socket.ReceiveTimeout = 200;
                    socket.ReceiveTimeout = 0;
                    var buffer = new byte[8];
                    Console.WriteLine($"timeout of 0: {socket.Receive(buffer)} {buffer[0]}");
                }

                using (var socket = Connect('l'))
                using (var stream = new NetworkStream(socket))
                {
                    stream.ReadTimeout = 200;
                    stream.ReadTimeout = System.Threading.Timeout.Infinite;
                    Console.WriteLine($"infinite timeout: {stream.ReadByte()}");
                }

                // As on desktop, a timeout is for the blocking calls only.
                using (var socket = Connect('l'))
                {
                    socket.ReceiveTimeout = 200;
                    var buffer = new byte[8];
                    Console.WriteLine($"asynchronous receive: {await socket.ReceiveAsync(buffer.AsMemory())} {buffer[0]}");
                }

                // A call's deadline ends with the call. One without a timeout, on another socket, waits past it: after a call that
                // timed out, and after one that succeeded, once its deadline has gone by.
                using (var timed = Connect('l'))
                using (var untimed = Connect('l'))
                {
                    timed.ReceiveTimeout = 200;
                    timed.Receive(new byte[8], 0, 8, SocketFlags.None, out var ended);
                    var buffer = new byte[8];
                    var count = untimed.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                    Console.WriteLine($"no timeout after {ended}: {error} {count} {buffer[0]}");
                }

                using (var timed = Connect('w'))
                {
                    timed.ReceiveTimeout = 1_000;
                    timed.Send(new byte[] { 1 });
                    timed.Receive(new byte[8], 0, 8, SocketFlags.None, out var ended);
                    await Task.Delay(1_100);
                    using var untimed = Connect('l');
                    var buffer = new byte[8];
                    var count = untimed.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                    Console.WriteLine($"no timeout after {ended}: {error} {count} {buffer[0]}");
                }

                // The timeout is for the whole send: a peer that reads a little at a time does not extend it. In pieces, since
                // Windows takes one large send whole, however little the peer reads, and then makes the next one wait.
                using (var socket = Connect('s'))
                {
                    socket.SendTimeout = 500;
                    var piece = new byte[1 << 20];
                    var error = SocketError.Success;
                    var elapsed = 0L;
                    for (var i = 0; i < 256 && error == SocketError.Success; i++)
                    {
                        var clock = Stopwatch.StartNew();
                        socket.Send(piece, 0, piece.Length, SocketFlags.None, out error);
                        elapsed = clock.ElapsedMilliseconds;
                    }

                    Console.WriteLine($"trickling reader: {error} {(elapsed >= 480 && elapsed < 2_500 ? "on time" : $"at {elapsed} ms")}");
                }

                // A peer that closes ends a waiting send with the connection's own error, and the connection. Which error is
                // the host's to say.
                using (var socket = Connect('c'))
                {
                    socket.SendTimeout = 20_000;
                    var piece = new byte[1 << 20];
                    var error = SocketError.Success;
                    var clock = Stopwatch.StartNew();
                    for (var i = 0; i < 256 && error == SocketError.Success; i++)
                    {
                        socket.Send(piece, 0, piece.Length, SocketFlags.None, out error);
                    }

                    var failed = error is not (SocketError.Success or SocketError.TimedOut) && clock.ElapsedMilliseconds < 10_000;
                    Console.WriteLine($"peer closes during a send: {(failed ? "failed" : $"{error} at {clock.ElapsedMilliseconds} ms")}, connected {socket.Connected}");
                }

                return 0;
            }
        }
        """;

    private const string PeersExpected = """
        dripping peer: 150 bytes, ordered True, timed out as expected True
        bytes at the deadline: 150 bytes, ordered True, timed out as expected True
        peer closes first: 0
        timeout of 0: 1 42
        infinite timeout: 42
        asynchronous receive: 1 42
        no timeout after TimedOut: Success 1 42
        no timeout after Success: Success 1 42
        trickling reader: TimedOut on time
        peer closes during a send: failed, connected False

        """;

    [Fact]
    public async Task ATimeoutHoldsAgainstASlowPeerAndLosesNoBytes()
    {
        using var peers = new Peers(smallBuffers: true);
        using var assets = TestAssets.Create();
        await Run(assets, PeersSource, ManagedExecutableCompletionShape.Asynchronous, PeersExpected, "--env", $"PEER_PORT={peers.Port}");
    }

    // Every blocking transfer three times over: before the program has set any timeout, with timeouts set and taken back,
    // and within a timeout that does not run out. The peers (Peers) answer late and read late, so that the waits are real,
    // and the reader reports what it got.
    private const string TransfersSource = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.Net;
        using System.Net.Sockets;
        using System.Text;

        public static class Program
        {
            private static Socket Connect(params byte[] request)
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(new IPEndPoint(IPAddress.Loopback, int.Parse(Environment.GetEnvironmentVariable("PEER_PORT")!)));
                socket.Send(request);
                return socket;
            }

            // The peer answers each byte with the next number, 100 ms later.
            private static string Receives(Action<Socket> prepare)
            {
                using var socket = Connect((byte)'w');
                prepare(socket);
                var buffer = new byte[4];
                var lists = new List<ArraySegment<byte>> { new(buffer, 0, 1), new(buffer, 1, 3) };
                EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte question = 10;
                string Ask(Func<int> receive)
                {
                    var clock = Stopwatch.StartNew();
                    socket.Send(new[] { question });
                    var count = receive();
                    var right = count == 1 && buffer[0] == question + 1;
                    question += 10;
                    return !right ? $"{count} bytes, {buffer[0]}" : clock.ElapsedMilliseconds >= 70 ? "waited" : "did not wait";
                }

                return $"{Ask(() => socket.Receive(buffer))} {Ask(() => socket.Receive(buffer.AsSpan()))} {Ask(() => socket.Receive(lists))} " +
                    $"{Ask(() => socket.ReceiveFrom(buffer, ref remote))} {Ask(() => socket.ReceiveFrom(buffer.AsSpan(), ref remote))}";
            }

            // The peer sends this socket 1 and then 2, 100 ms apart.
            private static string Datagrams(Action<Socket> prepare)
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                prepare(socket);
                var port = ((IPEndPoint)socket.LocalEndPoint!).Port;
                var clock = Stopwatch.StartNew();
                using var peer = Connect((byte)'u', (byte)(port >> 8), (byte)port);
                var buffer = new byte[4];
                EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                var flags = SocketFlags.None;
                var first = $"{socket.ReceiveFrom(buffer, ref remote)} {buffer[0]}";
                var second = $"{socket.ReceiveMessageFrom(buffer, 0, buffer.Length, ref flags, ref remote, out _)} {buffer[0]}";
                var waited = clock.ElapsedMilliseconds >= 150;
                using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                prepare(sender);
                var sent = sender.SendTo(new byte[] { 3, 4 }, socket.LocalEndPoint!);
                return $"{first}, {second}, {(waited ? "waited" : "did not wait")}, {sent} sent, {socket.ReceiveFrom(buffer, ref remote)} {buffer[0]} {buffer[1]}";
            }

            // The peer starts to read after 300 ms. A piece, like the file, is whole runs of 0 to 250.
            private static string Sends(Action<Socket> prepare)
            {
                var clock = Stopwatch.StartNew();
                using var socket = Connect((byte)'b');
                prepare(socket);
                var piece = new byte[251 * 4096];
                for (var i = 0; i < piece.Length; i++) piece[i] = (byte)(i % 251);
                var lists = new List<ArraySegment<byte>> { new(piece, 0, 1), new(piece, 1, piece.Length - 1) };
                var sent = 0L;
                for (var i = 0; i < 3; i++)
                {
                    sent += socket.Send(piece);
                    sent += socket.Send(piece.AsSpan());
                    sent += socket.Send(lists);
                    sent += socket.SendTo(piece, socket.RemoteEndPoint!);
                }

                var waited = clock.ElapsedMilliseconds >= 250;
                socket.SendFile("/data/runs.bin");
                socket.Shutdown(SocketShutdown.Send);
                var answer = new byte[64];
                var length = 0;
                for (int count; (count = socket.Receive(answer, length, answer.Length - length, SocketFlags.None)) > 0;) length += count;
                return $"{sent} sent, {(waited ? "waited" : "did not wait")}, {Encoding.ASCII.GetString(answer, 0, length)}";
            }

            private static void All(string name, Action<Socket> prepare)
            {
                Console.WriteLine($"{name}: receives {Receives(prepare)}");
                Console.WriteLine($"{name}: datagrams {Datagrams(prepare)}");
                Console.WriteLine($"{name}: sends {Sends(prepare)}");
            }

            public static int Main()
            {
                All("no timeout yet", _ => { });
                All("timeout taken back", socket =>
                {
                    socket.ReceiveTimeout = 30;
                    socket.SendTimeout = 30;
                    socket.ReceiveTimeout = 0;
                    socket.SendTimeout = 0;
                });
                All("within the timeout", socket =>
                {
                    socket.ReceiveTimeout = 20_000;
                    socket.SendTimeout = 20_000;
                });
                return 0;
            }
        }
        """;

    private const string TransfersExpected = """
        no timeout yet: receives waited waited waited waited waited
        no timeout yet: datagrams 1 1, 1 2, waited, 2 sent, 2 3 4
        no timeout yet: sends 12337152 sent, waited, got 12537952 in order True
        timeout taken back: receives waited waited waited waited waited
        timeout taken back: datagrams 1 1, 1 2, waited, 2 sent, 2 3 4
        timeout taken back: sends 12337152 sent, waited, got 12537952 in order True
        within the timeout: receives waited waited waited waited waited
        within the timeout: datagrams 1 1, 1 2, waited, 2 sent, 2 3 4
        within the timeout: sends 12337152 sent, waited, got 12537952 in order True

        """;

    [Fact]
    public async Task EveryTransferWaitsForItsPeerWithoutATimeoutAndWithinOne()
    {
        using var peers = new Peers();
        using var assets = TestAssets.Create();
        var data = Path.Combine(assets.Directory, "data");
        Directory.CreateDirectory(data);
        // 200,800 bytes: more than one of SendFile's chunks.
        await File.WriteAllBytesAsync(Path.Combine(data, "runs.bin"),
            Enumerable.Range(0, 251 * 800).Select(i => (byte)(i % 251)).ToArray(), TestContext.Current.CancellationToken);

        await Run(assets, TransfersSource, ManagedExecutableCompletionShape.Synchronous, TransfersExpected,
            "--env", $"PEER_PORT={peers.Port}", "--dir", $"{data}::/data");
    }

    // The options that are not timeouts, in a program that sets none. The library's setters go through Socket.SetOption and
    // the program's own through the public SetSocketOption; both must do what they did before timeouts, so this test
    // passes without them too. That includes the options the network does not know, which fail with ProtocolOption, an IPv6
    // socket's Ttl among them.
    private const string OptionsSource = """
        using System;
        using System.Net;
        using System.Net.Sockets;

        public static class Program
        {
            private static void Set(string name, Action set)
            {
                string outcome;
                try
                {
                    set();
                    outcome = "set";
                }
                catch (SocketException e)
                {
                    outcome = e.SocketErrorCode.ToString();
                }
                catch (PlatformNotSupportedException)
                {
                    outcome = "not supported here";
                }
                catch (ObjectDisposedException)
                {
                    outcome = "disposed";
                }
                catch (Exception e)
                {
                    outcome = "failed " + e.Message;
                }

                Console.WriteLine($"{name}: {outcome}");
            }

            public static int Main()
            {
                using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                Set("ExclusiveAddressUse", () => listener.ExclusiveAddressUse = true);
                Console.WriteLine($"reads {listener.ExclusiveAddressUse}");
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen(1);
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(listener.LocalEndPoint!);
                Set("DontFragment off", () => socket.DontFragment = false);
                Set("DontFragment on", () => socket.DontFragment = true);
                Set("MulticastLoopback off", () => socket.MulticastLoopback = false);
                Set("MulticastLoopback on", () => socket.MulticastLoopback = true);
                Set("EnableBroadcast off", () => socket.EnableBroadcast = false);
                Set("EnableBroadcast on", () => socket.EnableBroadcast = true);
                using var six = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
                Set("IPv6 Ttl", () => six.Ttl = 64);
                Set("IPv6 MulticastLoopback off", () => six.MulticastLoopback = false);

                // UdpClient allows broadcasts itself when it is given the broadcast address, whatever the host then says.
                using var udp = new UdpClient(AddressFamily.InterNetwork);
                var before = udp.Client.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast);
                try
                {
                    udp.Connect(new IPEndPoint(IPAddress.Broadcast, 9));
                }
                catch (SocketException)
                {
                }

                Console.WriteLine($"UdpClient to the broadcast address: {before}, then {udp.Client.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast)}");

                Set("NoDelay by name", () => socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, 1));
                Set("KeepAlive by name", () => socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true));
                Console.WriteLine($"read {socket.NoDelay} {socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive)}");
                Set("DontFragment by name", () => socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.DontFragment, 0));
                Set("ReceiveLowWater by name", () => socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveLowWater, 1));
                // Timeouts' numbers at a level that has no timeouts.
                Set("ReceiveTimeout at IP", () => socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.ReceiveTimeout, 100));
                Set("SendTimeout at IP", () => socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.SendTimeout, 100));
                Console.WriteLine($"connected {socket.Connected}");

                six.Dispose();
                Set("closed, Ttl", () => six.Ttl = 64);
                Set("closed, by name", () => six.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, 1));
                return 0;
            }
        }
        """;

    private const string OptionsExpected = """
        ExclusiveAddressUse: set
        reads True
        DontFragment off: ProtocolOption
        DontFragment on: not supported here
        MulticastLoopback off: ProtocolOption
        MulticastLoopback on: not supported here
        EnableBroadcast off: set
        EnableBroadcast on: not supported here
        IPv6 Ttl: ProtocolOption
        IPv6 MulticastLoopback off: ProtocolOption
        UdpClient to the broadcast address: 0, then 1
        NoDelay by name: set
        KeepAlive by name: set
        read True 1
        DontFragment by name: ProtocolOption
        ReceiveLowWater by name: ProtocolOption
        ReceiveTimeout at IP: ProtocolOption
        SendTimeout at IP: ProtocolOption
        connected True
        closed, Ttl: disposed
        closed, by name: disposed

        """;

    [Fact]
    public Task OptionsThatAreNotTimeoutsDoWhatTheyDidBefore() =>
        Run(OptionsSource, ManagedExecutableCompletionShape.Synchronous, OptionsExpected);

    private static async Task Run(string source, ManagedExecutableCompletionShape completion, string expected)
    {
        using var assets = TestAssets.Create();
        await Run(assets, source, completion, expected);
    }

    private static async Task Run(
        TestAssets assets, string source, ManagedExecutableCompletionShape completion, string expected, params string[] host)
    {
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, completion, optimization: TestOptimization.Default, compilerOptimization: TestOptimization.Default);

        // Bounded from outside: a transfer that never times out blocks the program's only thread, so nothing in the program
        // can report it. The programs' own waits add up to less than 20 seconds.
        (int ExitCode, string Output, string Error) run;
        using (ProcessExits.Scope(TimeSpan.FromSeconds(60)))
        {
            run = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
                assets.Root, ["-S", "inherit-network", .. host, component]);
        }

        var report = $"exit code {run.ExitCode} at {TestOptimization.Default}\nstdout:\n{run.Output}\nstderr:\n{run.Error}";
        TestContext.Current.SendDiagnosticMessage(report);
        Assert.True(expected.ReplaceLineEndings("\n") == run.Output.ReplaceLineEndings("\n"), report);
        Assert.True(run.ExitCode == 0, report);
    }

    // What each connection does is the first byte it gets: d sends 150 numbered bytes one at a time and closes, l sends one
    // byte late, c sends nothing and closes, and s reads a little at a time. w answers each byte late with the next number, u
    // sends two datagrams to the port in the next two bytes, and b starts to read late and reports what it read.
    private sealed class Peers : IDisposable
    {
        private readonly CancellationTokenSource _stopped = new();
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Task _accepting;

        public Peers(bool smallBuffers = false)
        {
            // An accepted socket inherits a small buffer, so that a slow reader soon stops its sender.
            if (smallBuffers) _listener.Server.ReceiveBufferSize = 8192;
            _listener.Start();
            _accepting = Accept();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        private async Task Accept()
        {
            var peers = new List<Task>();
            try
            {
                while (true)
                {
                    peers.Add(Serve(await _listener.AcceptSocketAsync(_stopped.Token)));
                }
            }
            catch (OperationCanceledException)
            {
            }

            await Task.WhenAll(peers);
        }

        private async Task Serve(Socket socket)
        {
            using (socket)
            {
                try
                {
                    socket.NoDelay = true;
                    var buffer = new byte[4096];
                    await socket.ReceiveAsync(buffer.AsMemory(0, 1), _stopped.Token);
                    switch ((char)buffer[0])
                    {
                        case 'd':
                            for (var i = 0; i < 150; i++)
                            {
                                await Task.Delay(i % 25, _stopped.Token);
                                await socket.SendAsync(new[] { (byte)i }, _stopped.Token);
                            }

                            socket.Shutdown(SocketShutdown.Send);
                            break;
                        case 'l':
                            await Task.Delay(700, _stopped.Token);
                            buffer[0] = 42;
                            await socket.SendAsync(buffer.AsMemory(0, 1), _stopped.Token);
                            break;
                        case 'c':
                            await Task.Delay(100, _stopped.Token);
                            break;
                        case 's':
                            while (await socket.ReceiveAsync(buffer, _stopped.Token) != 0)
                            {
                                await Task.Delay(20, _stopped.Token);
                            }

                            break;
                        case 'w':
                            while (await socket.ReceiveAsync(buffer.AsMemory(0, 1), _stopped.Token) != 0)
                            {
                                await Task.Delay(100, _stopped.Token);
                                buffer[0]++;
                                await socket.SendAsync(buffer.AsMemory(0, 1), _stopped.Token);
                            }

                            break;
                        case 'u':
                            await socket.ReceiveAsync(buffer.AsMemory(0, 2), _stopped.Token);
                            var program = new IPEndPoint(IPAddress.Loopback, (buffer[0] << 8) | buffer[1]);
                            using (var datagrams = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                            {
                                for (var i = 1; i <= 2; i++)
                                {
                                    await Task.Delay(100, _stopped.Token);
                                    buffer[0] = (byte)i;
                                    await datagrams.SendToAsync(buffer.AsMemory(0, 1), program, _stopped.Token);
                                }
                            }

                            break;
                        case 'b':
                            await Task.Delay(300, _stopped.Token);
                            var received = 0L;
                            var ordered = true;
                            for (int count; (count = await socket.ReceiveAsync(buffer, _stopped.Token)) != 0; received += count)
                            {
                                for (var i = 0; i < count; i++) ordered &= buffer[i] == (byte)((received + i) % 251);
                            }

                            await socket.SendAsync(Encoding.ASCII.GetBytes($"got {received} in order {ordered}"), _stopped.Token);
                            break;
                    }
                }
                catch (Exception e) when (e is OperationCanceledException or SocketException)
                {
                    // The test ended, or the program closed the connection with bytes unread.
                }
            }
        }

        public void Dispose()
        {
            _stopped.Cancel();
            _accepting.GetAwaiter().GetResult();
            _listener.Dispose();
            _stopped.Dispose();
        }
    }

    // A program that sets no timeout and doesn't call the public SetSocketOption does not carry what ends a transfer at one,
    // even at O0, though it sets options by property and uses every kind of transfer; one that sets a timeout does.
    // A hot-reload build is not one of these: it keeps the support (see WasiNetworkTimeouts.Shared).
    private const string PayForUseSource = """
        using System.Net;
        using System.Net.Sockets;
        namespace SocketTimeoutPayForUse;

        public static class EntryPoint
        {
            public static int Untimed(int input)
            {
                using var client = new TcpClient { NoDelay = true, SendBufferSize = 65536, ReceiveBufferSize = 65536 };
                client.Connect(IPAddress.Loopback, input);
                var buffer = new byte[16];
                using var stream = client.GetStream();
                stream.Write(buffer, 0, buffer.Length);
                using var datagrams = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                EndPoint remote = new IPEndPoint(IPAddress.Loopback, input);
                datagrams.SendTo(buffer, remote);
                return stream.Read(buffer, 0, buffer.Length) + datagrams.ReceiveFrom(buffer, ref remote);
            }

            public static int Timed(int input)
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(IPAddress.Loopback, input);
                socket.ReceiveTimeout = 100;
                return socket.Receive(new byte[16]);
            }
        }
        """;

    [Theory]
    [InlineData("Untimed", FinalWasmOptimization.O0, false)]
    [InlineData("Untimed", FinalWasmOptimization.Oz, false)]
    [InlineData("Timed", FinalWasmOptimization.O0, true)]
    [InlineData("Timed", FinalWasmOptimization.Oz, true)]
    public void OnlyAProgramThatSetsATimeoutCarriesItsWaits(string method, FinalWasmOptimization level, bool carried)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("SocketTimeoutPayForUse", PayForUseSource);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], "SocketTimeoutPayForUse.EntryPoint",
            method, [new("run", "SocketTimeoutPayForUse.EntryPoint", method)], Target: WasmTarget.Wasm32,
            Optimization: level,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        var waits = result.Program.Methods.Values.Select(body => body.Method.DeclaringType.FullName)
            .Where(type => type?.EndsWith(".WasiNetworkTimeouts", StringComparison.Ordinal) == true ||
                type?.EndsWith(".SocketDeadline", StringComparison.Ordinal) == true)
            .Distinct().Order(StringComparer.Ordinal).ToArray();
        Assert.True(waits.Length == (carried ? 2 : 0), $"{method} at {level} carries {string.Join(", ", waits)}");
    }

    // A platform's own network, written against the public INetwork, has no way to give up at a timeout. Setting one
    // fails as an OS without the option fails it, instead of leaving blocking calls to ignore it; an infinite timeout
    // is still accepted.
    private const string UntimedNetworkSource = """
        using System;
        using System.Net.Sockets;
        using System.Runtime.InteropServices.WebAssembly;

        [assembly: NetWasmPlatform(typeof(Program.UntimedPlatform))]

        public static class Program
        {
            public sealed class UntimedPlatform : WasiPlatform
            {
                public override INetwork Network => new UntimedNetwork();
            }

            // Opens and closes sockets and nothing else.
            private sealed class UntimedNetwork : PlatformNetwork
            {
                public override SocketError Open(AddressFamily family, SocketType type, ProtocolType protocol, out long socket)
                {
                    socket = 1;
                    return SocketError.Success;
                }

                public override void Close(long socket)
                {
                }
            }

            private static string Try(Action set)
            {
                try
                {
                    set();
                    return "set";
                }
                catch (SocketException e)
                {
                    return e.SocketErrorCode.ToString();
                }
            }

            public static int Main()
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                var receive = Try(() => socket.ReceiveTimeout = 300);
                var send = Try(() => socket.SendTimeout = 300);
                var infinite = Try(() =>
                {
                    socket.ReceiveTimeout = 0;
                    socket.SendTimeout = -1;
                });
                Console.WriteLine($"receive {receive}, send {send}, infinite {infinite}");
                return 0;
            }
        }
        """;

    [Fact]
    public Task ATimeoutOnANetworkThatCannotEnforceItIsUnsupported() =>
        Run(UntimedNetworkSource, ManagedExecutableCompletionShape.Synchronous,
            "receive OperationNotSupported, send OperationNotSupported, infinite set\n");
}
